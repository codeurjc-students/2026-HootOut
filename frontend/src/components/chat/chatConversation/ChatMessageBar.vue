<script setup lang="ts">
  import EmojiPicker from '@/components/shared/emoji/EmojiPicker.vue'
  import EmojiSuggestions from '@/components/shared/emoji/EmojiSuggestions.vue'
  import FilePreviewList from '@/components/shared/filePreview/FilePreviewList.vue'
  import { useConversationEmojis } from '@/composables/useConversationEmojis'
  import { useEmojiAutocomplete } from '@/composables/useEmojiAutocomplete'
  import { toCustomEmojiTokens } from '@/services/emoji/customEmojis'
  import { insertAtCaret } from '@/services/emoji/textInsertion'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService'
  import MediaFileService from '@/services/mediaFile/MediaFileService'
  import { conversationStore } from '@/stores/conversation'
  import type { ChatMessage, EmojiItem, MessageAttachment } from '@/types'
  import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue'

  const { chatName } = defineProps<{
    chatName: string
  }>()

  const conversation = conversationStore()

  const message = ref('')
  const fileInput = ref<HTMLInputElement>()
  const attachments = ref<MessageAttachment[]>([])
  const uploading = ref(false)
  const messageInput = ref<HTMLInputElement>()
  const messageBar = ref<HTMLElement>()
  const pickerOpen = ref(false)

  const serverEmojis = useConversationEmojis()
  const autocomplete = useEmojiAutocomplete(message, messageInput, serverEmojis.emojis)

  const canSend = computed(
    () => !uploading.value && (message.value.trim() !== '' || attachments.value.length > 0)
  )

  async function sendMessage() {
    const conversationId = conversation.currentConversationId
    if (!conversationId || !canSend.value) return

    // The input is emptied at once, so the user can keep writing while the message is sent
    const typed = message.value.trim()
    // ":name:" of the emojis of the server becomes "<:name:id>"; the input keeps what was typed
    const content = toCustomEmojiTokens(typed, serverEmojis.emojis.value)
    const sentAttachments = attachments.value
    message.value = ''
    attachments.value = []
    autocomplete.close()

    const chatMessage = {
      content,
      attachments: sentAttachments.map((x) => ({ mediaFileId: x.mediaFileId })),
    } as ChatMessage

    let ackId: string | undefined
    try {
      const ack = wsMessageService.sendMessage(conversationId, chatMessage)
      ackId = ack.id
      // Shown as pending, with the time it was sent, until the ack arrives
      conversation.addPendingMessage(ack.id, {
        ...chatMessage,
        createdAt: new Date().toISOString(),
      })

      conversation.confirmMessage(await ack.promise)
    } catch (err) {
      // Not sent: the message goes back to the input so it can be sent again
      if (ackId) conversation.removePendingMessage(ackId)
      if (message.value === '') message.value = typed
      attachments.value = [...sentAttachments, ...attachments.value]
    }
  }

  function onMessageKeydown(event: KeyboardEvent) {
    // Keys used by the open suggestions do not send the message
    if (autocomplete.onKeydown(event)) return
    // Enter while an IME is composing a character only confirms the character
    if (event.key === 'Enter' && !event.isComposing) sendMessage()
  }

  function togglePicker() {
    pickerOpen.value = !pickerOpen.value
    if (pickerOpen.value) serverEmojis.refresh()
  }

  function closePicker() {
    pickerOpen.value = false
    messageInput.value?.focus()
  }

  // The emoji goes where the caret was; the input keeps its selection while the picker has focus
  function insertEmoji(item: EmojiItem) {
    const el = messageInput.value
    const edit = insertAtCaret(
      message.value,
      item.emoji,
      el?.selectionStart ?? null,
      el?.selectionEnd ?? null
    )
    message.value = edit.value
    nextTick(() => {
      if (!el) return
      el.value = edit.value
      el.setSelectionRange(edit.caret, edit.caret)
    })
  }

  // A click outside the message bar closes the picker and the suggestions
  function onDocumentMousedown(event: MouseEvent) {
    if (messageBar.value && !messageBar.value.contains(event.target as Node)) {
      pickerOpen.value = false
      autocomplete.close()
    }
  }

  onMounted(() => document.addEventListener('mousedown', onDocumentMousedown))
  onBeforeUnmount(() => document.removeEventListener('mousedown', onDocumentMousedown))

  function selectFile() {
    fileInput.value?.click()
  }

  async function uploadFile() {
    const input = fileInput.value
    const file = input?.files?.item(0)
    if (!input || !file) return

    uploading.value = true
    try {
      const response = await MediaFileService.uploadFile(file)
      if (response)
        attachments.value.push({
          mediaFileId: response.id,
          contentType: response.contentType,
          url: response.url,
          fileName: response.fileName,
        })
    } catch (err) {
      // TODO: show the error to the user
    } finally {
      uploading.value = false
      // Lets the same file be selected again
      input.value = ''
    }
  }

  function removeFile(file: MessageAttachment) {
    attachments.value = attachments.value.filter((x) => x.mediaFileId != file.mediaFileId)
  }
</script>

<template>
  <div class="max-w-screen pt-2 border-top-1">
    <FilePreviewList
      v-if="attachments.length > 0"
      :files="attachments"
      :canRemove="true"
      @remove="removeFile"
    />
    <div ref="messageBar" class="relative m-4 mt-0">
      <div v-if="pickerOpen" class="absolute right-0 bottom-full z-10 mb-2 md:right-[10%]">
        <EmojiPicker
          :custom-emojis="serverEmojis.emojis.value"
          :server-name="serverEmojis.serverName.value"
          @select="insertEmoji"
          @close="closePicker"
        />
      </div>
      <div
        v-if="autocomplete.isOpen.value"
        class="absolute bottom-full left-0 z-10 mb-2 md:left-[10%]"
      >
        <EmojiSuggestions
          :suggestions="autocomplete.suggestions.value"
          :active-index="autocomplete.activeIndex.value"
          @select="autocomplete.select"
        />
      </div>
      <div
        class="max-width-full m-0 flex h-12 items-center rounded-[10px] border-1 background-primary p-3 md:mx-auto md:max-w-[80%]"
      >
        <div id="message-box-icons" class="flex items-center">
          <button
            type="button"
            class="inline-btn material-symbols-sharp pointer"
            aria-label="Attach file"
            :disabled="uploading"
            @click="selectFile"
          >
            add
          </button>
          <input id="file-input" ref="fileInput" type="file" hidden @change="uploadFile" />
        </div>
        <input
          ref="messageInput"
          v-model="message"
          type="text"
          id="message-input"
          aria-label="Write a message"
          class="h-full grow! pl-4!"
          @input="autocomplete.onInput"
          @keydown="onMessageKeydown"
          @blur="autocomplete.close"
          :placeholder="`Write a message to ${chatName}`"
          autocomplete="off"
        />
        <button
          type="button"
          class="inline-btn pointer material-symbols-sharp mr-2"
          id="emoji-btn"
          aria-label="Emojis"
          :aria-expanded="pickerOpen"
          @click="togglePicker"
        >
          mood
        </button>
        <button
          type="button"
          class="inline-btn pointer material-symbols-sharp"
          id="wsmessage-btn"
          aria-label="Send message"
          :disabled="!canSend"
          @click="sendMessage"
        >
          send
        </button>
      </div>
    </div>
  </div>
</template>

<style>
  #message-input {
    all: unset;
  }
</style>
