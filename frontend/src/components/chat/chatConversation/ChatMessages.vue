<script setup lang="ts">
  import { useConversationEmojis } from '@/composables/useConversationEmojis'
  import FilePreviewList from '@/components/shared/filePreview/FilePreviewList.vue'
  import UserTag from '@/components/shared/UserTag.vue'
  import { dateTimeMapper } from '@/services/common/utils'
  import { conversationStore } from '@/stores/conversation'
  import { userInfoStore } from '@/stores/userInfo'
  import { ChatMessageType } from '@/types'
  import type { ChatMessage } from '@/types'
  import { storeToRefs } from 'pinia'
  import { computed, ref, watch } from 'vue'
  import MessageContent from './MessageContent.vue'
  import MessageSticker from './MessageSticker.vue'

  const conversation = conversationStore()
  const endOfList = ref<HTMLDivElement>()

  const { currentMessages, pendingMessages, lastPage, currentConversationId } =
    storeToRefs(conversation)
  const { user } = storeToRefs(userInfoStore())
  // A pending message has no emojis from the API yet: the ones of the server are used
  const { emojis: serverEmojis } = useConversationEmojis()

  // Pending messages of the open conversation, by the id of the message that sent them
  const pendingMessagesList = computed<Record<string, ChatMessage>>(() => {
    if (currentConversationId.value) {
      return pendingMessages.value[currentConversationId.value] ?? {}
    }
    return {}
  })

  const loadingOlder = ref(false)

  async function getOlderMessages() {
    if (loadingOlder.value) return

    loadingOlder.value = true
    try {
      await conversation.getNextMessages()
    } catch (err) {
      // TODO: show the error to the user. The button stays, so it can be retried.
    } finally {
      loadingOlder.value = false
    }
  }

  function goToEndOfMessages() {
    endOfList.value!.scrollIntoView()
  }
</script>

<template>
  <div id="messages-list" class="flex min-h-full flex-col-reverse overflow-y-auto">
    <div class="pb-2" ref="endOfList" />
    <div
      class="pending-message px-4 opacity-25"
      v-for="(message, id) in pendingMessagesList"
      :key="id"
    >
      <div class="font-semibold">{{ user.username }} {{ dateTimeMapper(message.createdAt) }}</div>
      <div>
        <MessageSticker
          v-if="message.type === ChatMessageType.Sticker"
          :sticker="message.sticker"
        />
        <MessageContent v-else :content="message.content" :custom-emojis="serverEmojis" />
      </div>
    </div>

    <div
      v-for="message in currentMessages"
      :key="message.id"
      class="chat-message px-4 py-2 border-bottom-1-dark"
      :class="{ 'background-soft': message.author.username == user.username }"
    >
      <div class="flex items-center">
        <UserTag :user="message.author"></UserTag>
        <span class="px-4 text-sm"> {{ dateTimeMapper(message.createdAt) }} </span>
      </div>

      <div v-if="message.type === ChatMessageType.Sticker" class="pl-4">
        <MessageSticker :sticker="message.sticker" />
      </div>
      <template v-else>
        <FilePreviewList
          v-if="message.attachments?.length"
          :files="message.attachments"
          :can-download="true"
        />
        <div class="pl-4">
          <MessageContent :content="message.content" :custom-emojis="message.customEmojis" />
        </div>
      </template>
    </div>
    <button
      type="button"
      @click="getOlderMessages"
      v-if="lastPage?.next"
      :disabled="loadingOlder"
      class="get-more-messages-btn pointer mx-4 my-2 rounded-sm border-1 background-soft px-4 py-2"
    >
      Get Older Messages
    </button>
  </div>
</template>

<style>
  .get-more-messages-btn:hover {
    background-color: rgb(var(--color-background-light));
  }
</style>
