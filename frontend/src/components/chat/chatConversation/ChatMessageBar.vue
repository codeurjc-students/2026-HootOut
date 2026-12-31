<script setup lang="ts">
  import EmojiPicker from '@/components/shared/emoji/EmojiPicker.vue'
  import EmojiSuggestions from '@/components/shared/emoji/EmojiSuggestions.vue'
  import MessageEditor from '@/components/shared/emoji/MessageEditor.vue'
  import FilePreviewList from '@/components/shared/filePreview/FilePreviewList.vue'
  import StickerPicker from '@/components/shared/sticker/StickerPicker.vue'
  import { useConversationEmojis } from '@/composables/useConversationEmojis'
  import { useConversationStickers } from '@/composables/useConversationStickers'
  import { emojiText, useEmojiAutocomplete } from '@/composables/useEmojiAutocomplete'
  import { toCustomEmojiTokens } from '@/services/emoji/customEmojis'
  import { MAX_MESSAGE_LENGTH } from '@/services/chatMessage/messageRules'
  import wsMessageService from '@/services/common/websocketsMessage/WebSocketsMessageService'
  import MediaFileService from '@/services/mediaFile/MediaFileService'
  import { conversationStore } from '@/stores/conversation'
  import { ChatMessageType } from '@/types'
  import type {
    ChatMessage,
    CreateStickerMessage,
    EmojiItem,
    MessageAttachment,
    ServerSticker,
  } from '@/types'
  import { computed, onBeforeUnmount, onMounted, ref } from 'vue'

  // The counter shows up when the message gets close to the limit
  const SHOW_LENGTH_FROM = MAX_MESSAGE_LENGTH - 500

  const { chatName } = defineProps<{
    chatName: string
  }>()

  const conversation = conversationStore()

  const message = ref('')
  const fileInput = ref<HTMLInputElement>()
  const attachments = ref<MessageAttachment[]>([])
  const uploading = ref(false)
  const messageInput = ref<InstanceType<typeof MessageEditor>>()
  const messageBar = ref<HTMLElement>()
  const pickerOpen = ref(false)
  const stickerPickerOpen = ref(false)

  const serverEmojis = useConversationEmojis()
  const serverStickers = useConversationStickers()
  const autocomplete = useEmojiAutocomplete(message, messageInput, serverEmojis.emojis)

  // ":name:" of the emojis of the server (e.g. pasted as text) becomes "<:name:id>"
  const content = computed(() =>
    toCustomEmojiTokens(message.value.trim(), serverEmojis.emojis.value)
  )
  const tooLong = computed(() => content.value.length > MAX_MESSAGE_LENGTH)

  const canSend = computed(
    () =>
      !uploading.value &&
      !tooLong.value &&
      (message.value.trim() !== '' || attachments.value.length > 0)
  )

  async function sendMessage() {
    const conversationId = conversation.currentConversationId
    if (!conversationId || !canSend.value) return

    // The editor is emptied at once, so the user can keep writing while the message is sent
    const typed = message.value.trim()
    const sentContent = content.value
    const sentAttachments = attachments.value
    message.value = ''
    attachments.value = []
    autocomplete.close()

    const chatMessage = {
      content: sentContent,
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
      // Not sent: the message goes back to the editor so it can be sent again
      if (ackId) conversation.removePendingMessage(ackId)
      if (message.value === '') message.value = typed
      attachments.value = [...sentAttachments, ...attachments.value]
    }
  }

  /** A sticker is a message of its own: it is sent at once and what is in the editor stays there */
  async function sendSticker(sticker: ServerSticker) {
    const conversationId = conversation.currentConversationId
    if (!conversationId) return
    stickerPickerOpen.value = false
    messageInput.value?.focus()

    const request: CreateStickerMessage = {
      type: ChatMessageType.Sticker,
      stickerId: sticker.id,
      content: '',
      attachments: [],
    }

    let ackId: string | undefined
    try {
      const ack = wsMessageService.sendMessage(conversationId, request)
      ackId = ack.id
      // Shown as pending with the sticker of the server until the ack arrives
      conversation.addPendingMessage(ack.id, {
        content: '',
        attachments: [],
        type: ChatMessageType.Sticker,
        sticker: { id: sticker.id, name: sticker.name, url: sticker.url },
        createdAt: new Date().toISOString(),
      } as unknown as ChatMessage)

      conversation.confirmMessage(await ack.promise)
    } catch {
      if (ackId) conversation.removePendingMessage(ackId)
    }
  }

  async function onMessageKeydown(event: KeyboardEvent) {
    // Keys used by the open suggestions do not send the message
    if (autocomplete.onKeydown(event)) return
    // After picking an emoji the focus is back in the editor, with the picker still open
    if (event.key === 'Escape' && (pickerOpen.value || stickerPickerOpen.value)) {
      pickerOpen.value = false
      stickerPickerOpen.value = false
      return
    }
    // Enter while an IME is composing a character only confirms the character
    if (event.key === 'Enter' && !event.isComposing) {
      // The message has one line: Enter (with Shift too) never adds a line break
      event.preventDefault()
      if (!event.shiftKey) await sendMessage()
    }
  }

  function togglePicker() {
    pickerOpen.value = !pickerOpen.value
    if (pickerOpen.value) {
      stickerPickerOpen.value = false
      serverEmojis.refresh()
    }
  }

  // Only one of the pickers is open at a time
  function toggleStickerPicker() {
    stickerPickerOpen.value = !stickerPickerOpen.value
    if (stickerPickerOpen.value) {
      pickerOpen.value = false
      serverStickers.refresh()
    }
  }

  function closeStickerPicker() {
    stickerPickerOpen.value = false
    messageInput.value?.focus()
  }

  function closePicker() {
    pickerOpen.value = false
    messageInput.value?.focus()
  }

  // The emoji goes where the caret was: the editor keeps its selection while the picker has focus
  function insertEmoji(item: EmojiItem) {
    messageInput.value?.insertAtSelection(emojiText(item))
  }

  // A click outside the message bar closes the picker and the suggestions
  function onDocumentMousedown(event: MouseEvent) {
    if (messageBar.value && !messageBar.value.contains(event.target as Node)) {
      pickerOpen.value = false
      stickerPickerOpen.value = false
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
  <div class="max-w-screen pt-2 border-top-1 md:max-w-full">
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
        v-if="stickerPickerOpen && serverStickers.canUse.value"
        class="absolute right-0 bottom-full z-10 mb-2 md:right-[10%]"
      >
        <StickerPicker
          :stickers="serverStickers.stickers.value"
          :server-name="serverStickers.serverName.value"
          :loading="serverStickers.loading.value"
          @select="sendSticker"
          @close="closeStickerPicker"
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
        class="itemSs-center m-0 flex h-12 max-w-full rounded-[10px] border-1 background-primary p-3 md:mx-auto md:max-w-[80%]"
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
        <MessageEditor
          ref="messageInput"
          v-model="message"
          id="message-input"
          aria-label="Write a message"
          class="min-w-0 grow pl-4"
          :custom-emojis="serverEmojis.emojis.value"
          :placeholder="`Write a message to ${chatName}`"
          @input="autocomplete.onInput"
          @keydown="onMessageKeydown"
          @blur="autocomplete.close"
        />
        <span
          v-if="content.length >= SHOW_LENGTH_FROM"
          id="message-length"
          class="mx-2 shrink-0 text-xs"
          :class="{ 'color-warning font-semibold': tooLong }"
          role="status"
          >{{ content.length }} / {{ MAX_MESSAGE_LENGTH }}</span
        >
        <button
          v-if="serverStickers.canUse.value"
          type="button"
          class="inline-btn pointer material-symbols-sharp mr-2"
          id="sticker-btn"
          aria-label="Stickers"
          :aria-expanded="stickerPickerOpen"
          @click="toggleStickerPicker"
        >
          sticker
        </button>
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
