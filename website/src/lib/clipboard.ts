/**
 * Copies text for the visitor after they click something that says it copies.
 * Quietly does nothing where the browser won't allow it (an insecure page).
 */
export function copyText(text: string) {
  navigator.clipboard?.writeText(text).catch(() => {})
}
