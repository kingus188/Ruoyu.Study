const UUID_BYTE_LENGTH = 16
const RANDOM_BYTE_RANGE = 256
const VERSION_BYTE_INDEX = 6
const VARIANT_BYTE_INDEX = 8
const VERSION_NIBBLE_MASK = 0x0f
const VERSION_4_NIBBLE = 0x40
const VARIANT_MASK = 0x3f
const VARIANT_10 = 0x80
/** Version 4 UUID; plain-HTTP deployments have no crypto.randomUUID. */
export function newId() {
  const source = globalThis.crypto
  if (source && typeof source.randomUUID === 'function') return source.randomUUID()
  const bytes = new Uint8Array(UUID_BYTE_LENGTH)
  if (source && typeof source.getRandomValues === 'function') source.getRandomValues(bytes)
  else bytes.forEach((_, i) => { bytes[i] = Math.floor(Math.random() * RANDOM_BYTE_RANGE) })
  bytes[VERSION_BYTE_INDEX] = (bytes[VERSION_BYTE_INDEX]! & VERSION_NIBBLE_MASK) | VERSION_4_NIBBLE
  bytes[VARIANT_BYTE_INDEX] = (bytes[VARIANT_BYTE_INDEX]! & VARIANT_MASK) | VARIANT_10
  const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('')
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`
}
