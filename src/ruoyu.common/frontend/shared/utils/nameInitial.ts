/** First letter of a name for an avatar. A name that opens with a digit or a symbol, such as the masked
    phone number of an account without a display name, says nothing as one character, so the role's own
    character stands in for it. */
export function nameInitial(name: string | null | undefined, fallback: string): string {
  const first = Array.from(name?.trim() || '')[0] || ''
  return /\p{L}/u.test(first) ? first.toUpperCase() : fallback
}
