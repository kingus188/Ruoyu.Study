// An assistant shows its pairing code as 12 hexadecimal characters, often split into groups.
export const PAIRING_CODE_LENGTH = 12

/** Upper-case hexadecimal characters only, so spaces, dashes and full-width input still count. */
export const cleanPairingCode = (text: string) =>
  text.normalize('NFKC').toUpperCase().replace(/[^0-9A-F]/g, '').slice(0, PAIRING_CODE_LENGTH)

/** Three groups of four, the way the field shows it. */
export const formatPairingCode = (code: string) => code.replace(/.{4}(?=.)/g, '$& ')

/** The complete code inside a pasted message, whose other words may also hold A-F letters. */
export function findPairingCode(text: string) {
  const found = text.normalize('NFKC').match(/(?<![0-9a-z])(?:[0-9a-f]{4}[\s-]*){2}[0-9a-f]{4}(?![0-9a-z])/i)
  return found ? cleanPairingCode(found[0]) : ''
}
