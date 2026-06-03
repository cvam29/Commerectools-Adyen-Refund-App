// One correlation id flows frontend → API → gateway → webhook → reconciliation.

export function newCorrelationId(): string {
  const cryptoObj = globalThis.crypto as Crypto | undefined
  if (cryptoObj?.randomUUID) {
    return cryptoObj.randomUUID()
  }
  // Fallback for environments without crypto.randomUUID.
  return `corr-${Math.random().toString(36).slice(2)}${Math.random().toString(36).slice(2)}`
}
