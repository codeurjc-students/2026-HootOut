<script setup lang="ts">
  const emit = defineEmits<{
    (e: 'input', event: InputEvent): void
  }>()

  const { value } = defineProps<{
    value?: string | null
    placeholder?: string | undefined
    label: string | undefined
  }>()
</script>

<template>
  <div class="search-input py-4">
    <div class="custom-form-label-wrapper text-left">
      <label for="search-member-name">{{ label }}</label>
    </div>
    <div class="custom-form-input-wrapper relative">
      <span class="material-symbols-sharp absolute px-1">search</span>
      <input
        id="search-member-name"
        class="custom-form-text-input pl-8!"
        type="text"
        required
        :placeholder="placeholder"
        minlength="3"
        maxlength="50"
        autocomplete="off"
        :value="value"
        @input="(event) => emit('input', event)"
      />
    </div>
  </div>
</template>
