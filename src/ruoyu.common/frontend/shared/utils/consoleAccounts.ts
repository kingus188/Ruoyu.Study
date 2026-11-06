/** A SignaCore account as the administration consoles show it (ADR-0030). */
export interface ConsoleAccount {
  userId: string
  username: string | null
  displayName: string | null
  phone: string | null
  /** From account search; false for an account disabled in SignaCore. */
  isActive?: boolean | null
}

export function accountLabel(account: ConsoleAccount): string {
  return account.username || account.displayName || account.phone || account.userId.slice(0, 8)
}
