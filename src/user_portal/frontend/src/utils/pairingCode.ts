// An assistant shows its pairing code as 12 hexadecimal characters, often split into groups.
export const PAIRING_CODE_LENGTH = 12

/** Upper-case hexadecimal characters only, so spaces, dashes and full-width input still count. */
export const cleanPairingCode = (text: string) =>
  text.normalize('NFKC').toUpperCase().replace(/[^0-9A-F]/g, '').slice(0, PAIRING_CODE_LENGTH)

/** Three groups of four, the way the field shows it. */
export const formatPairingCode = (code: string) => code.replace(/.{4}(?=.)/g, '$& ')

/** The complete code inside a pasted message, whose other words may also hold A-F letters. An unbroken code
    wins; otherwise neighbouring groups that add up to one, taking the last when a word such as "face" fits too. */
export function findPairingCode(text: string) {
  const plain = text.normalize('NFKC')
  const whole = plain.match(/(?<![0-9a-z])[0-9a-f]{12}(?![0-9a-z])/i)
  if (whole) return cleanPairingCode(whole[0])
  let found = ''
  for (const [run] of plain.matchAll(/(?<![0-9a-z])[0-9a-f]+(?:[\s\p{Pd}·]+[0-9a-f]+)*(?![0-9a-z])/giu)) {
    const groups = run.split(/[^0-9a-f]+/i)
    groups.forEach((_, start) => {
      let joined = ''
      for (let end = start; end < groups.length && joined.length < PAIRING_CODE_LENGTH; end++) joined += groups[end]
      if (joined.length === PAIRING_CODE_LENGTH) found = joined
    })
  }
  return cleanPairingCode(found)
}
