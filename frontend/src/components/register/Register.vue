<script setup lang="ts">
  import { getValidationErrors } from '@/services/common/utils'
  import { useAuthStore } from '@/stores/auth'
  import { ApiError, ValidationError } from '@/types'
  import { computed, reactive, ref } from 'vue'
  import { useRouter } from 'vue-router'

  const auth = useAuthStore()
  const router = useRouter()

  const form = reactive({ username: '', email: '', password: '', confirmPassword: '' })
  const submitting = ref(false)
  const error = ref('')
  const formErrors = ref(new Map<string, Map<string, string>>())

  const passwordsMatch = computed(() => form.password === form.confirmPassword)
  const canSubmit = computed(
    () =>
      !submitting.value &&
      form.username.trim() !== '' &&
      form.email.trim() !== '' &&
      form.password !== '' &&
      passwordsMatch.value
  )

  async function onSubmit() {
    if (!canSubmit.value) return

    error.value = ''
    submitting.value = true
    formErrors.value = new Map()

    try {
      await auth.register(form.username.trim(), form.email.trim(), form.password)
      await router.push({ name: 'chat' }) // registering also signs the user in
    } catch (err) {
      // 4xx errors carry a message the user can act on (e.g. "username already taken").
      error.value =
        err instanceof ApiError && err.status < 500
          ? err.message
          : 'Something went wrong. Please try again.'

      if (err instanceof ValidationError && err.status == 400) {
        error.value = 'Please review the form.'
        formErrors.value = getValidationErrors(err)
      }
    } finally {
      form.password = ''
      form.confirmPassword = ''
      submitting.value = false
    }
  }
</script>

<template>
  <section id="register" class="h-full w-full background-soft p-0 md:pt-20">
    <div class="custom-form-wrapper">
      <h1 class="text-3xl">Create Account</h1>
      <form class="custom-form" id="register-form" novalidate @submit.prevent="onSubmit">
        <p v-if="error" class="custom-form-error" role="alert">{{ error }}</p>

        <div class="custom-form-row">
          <div class="custom-form-label-wrapper">
            <label for="username">Username</label>
          </div>
          <div class="custom-form-input-wrapper">
            <input
              id="username"
              class="custom-form-text-input"
              v-model="form.username"
              type="text"
              autocomplete="username"
              required
              placeholder="Username"
            />
          </div>
          <p
            v-for="err in formErrors.get('Username')?.values()"
            :key="err"
            class="custom-form-error"
          >
            {{ err }}
          </p>
        </div>
        <div class="custom-form-row">
          <div class="custom-form-label-wrapper">
            <label for="email">Email</label>
          </div>
          <div class="custom-form-input-wrapper">
            <input
              id="email"
              class="custom-form-text-input"
              v-model="form.email"
              type="email"
              autocomplete="email"
              required
              placeholder="Email"
            />
          </div>
          <p v-for="err in formErrors.get('Email')?.values()" :key="err" class="custom-form-error">
            {{ err }}
          </p>
        </div>

        <div class="custom-form-row">
          <div class="custom-form-label-wrapper">
            <label for="password">Password</label>
          </div>
          <div class="custom-form-input-wrapper">
            <input
              id="password"
              class="custom-form-text-input"
              type="password"
              v-model="form.password"
              autocomplete="new-password"
              required
              placeholder="Password"
            />
          </div>
          <p
            v-for="err in formErrors.get('Password')?.values()"
            :key="err"
            class="custom-form-error"
          >
            {{ err }}
          </p>
        </div>

        <div class="custom-form-row">
          <div class="custom-form-label-wrapper">
            <label for="confirm-password">Confirm Password</label>
          </div>
          <div class="custom-form-input-wrapper">
            <input
              class="custom-form-text-input"
              id="confirm-password"
              type="password"
              v-model="form.confirmPassword"
              autocomplete="new-password"
              placeholder="Confirm Password"
              :aria-invalid="form.confirmPassword !== '' && !passwordsMatch"
              required
            />
          </div>
          <p v-if="form.confirmPassword !== '' && !passwordsMatch" class="custom-form-error">
            The passwords don't match.
          </p>
        </div>

        <button class="button-action" type="submit" :disabled="!canSubmit">
          {{ submitting ? 'Creating Account' : 'Create Account' }}
        </button>
      </form>
      <div class="custom-form-link">
        <RouterLink :to="{ name: 'login' }">Log In</RouterLink>
      </div>
    </div>
  </section>
</template>
