import { toast, type ExternalToast } from 'vue-sonner'
import { ApiError, ValidationError } from '@/types'

export const GENERIC_ERROR_MESSAGE = 'Something went wrong. Please try again.'

export interface ErrorToastOptions extends ExternalToast {
  // Message shown when the error does not carry one that can be shown to the user
  fallback?: string
}

export interface PromiseToastMessages<T> {
  loading: string
  success: string | ((data: T) => string)
  // Message shown when the error does not carry one that can be shown to the user
  error?: string
}

/**
 * Turns any error into a message that can be shown to the user.
 * - Validation errors (400 with a list): the first message of the list.
 * - API errors below 500: the message sent by the backend.
 * - Anything else (500s, network errors, bugs): the fallback, so no internal detail leaks.
 */
export function getErrorMessage(err: unknown, fallback: string = GENERIC_ERROR_MESSAGE): string {
  if (err instanceof ValidationError) {
    const first = err.errors.find((e) => e.errorMessage?.trim())
    return first?.errorMessage ?? fallback
  }
  if (err instanceof ApiError && err.status < 500 && err.message.trim() !== '') {
    return err.message
  }
  return fallback
}

function success(message: string, options?: ExternalToast) {
  return toast.success(message, options)
}

function info(message: string, options?: ExternalToast) {
  return toast.info(message, options)
}

function warning(message: string, options?: ExternalToast) {
  return toast.warning(message, options)
}

/** Shows an error toast. Accepts an error (ApiError, ValidationError...) or a message. */
function error(err: unknown, options: ErrorToastOptions = {}) {
  const { fallback, ...toastOptions } = options
  const message = typeof err === 'string' ? err : getErrorMessage(err, fallback)
  return toast.error(message, toastOptions)
}

/**
 * Shows a loading toast while the promise runs, and turns it into a success or error toast.
 * Returns the same promise, so the caller can await it and handle the result or the error.
 */
function promise<T>(action: Promise<T>, messages: PromiseToastMessages<T>): Promise<T> {
  toast.promise(action, {
    loading: messages.loading,
    success: (data: T) =>
      typeof messages.success === 'function' ? messages.success(data) : messages.success,
    error: (err: unknown) => getErrorMessage(err, messages.error),
  })
  return action
}

function dismiss(id?: string | number) {
  return toast.dismiss(id)
}

export const notify = { success, info, warning, error, promise, dismiss }

export default notify
