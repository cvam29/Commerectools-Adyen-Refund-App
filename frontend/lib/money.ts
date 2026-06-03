// Mirrors the backend Money rule: amounts are integer minor units + an explicit currency.
// Division happens only for DISPLAY; all comparison/guard math stays in integer minor units.
// The server remains the source of truth for money — this is presentation + a client guard.

export interface MoneyDto {
  minorUnits: number
  currency: string
  fractionDigits: number
}

/** Formats minor units as a display string, e.g. 1234/2 → "12.34 USD", 500/0 → "500 JPY". */
export function formatMoney(money: MoneyDto): string {
  const { minorUnits, currency, fractionDigits } = money
  const negative = minorUnits < 0
  const abs = Math.abs(minorUnits)

  if (fractionDigits === 0) {
    return `${negative ? '-' : ''}${abs} ${currency}`
  }

  const divisor = 10 ** fractionDigits
  const major = Math.floor(abs / divisor)
  const minor = (abs % divisor).toString().padStart(fractionDigits, '0')
  return `${negative ? '-' : ''}${major}.${minor} ${currency}`
}

/** Integer line amount: unit price (minor units) × quantity. Never rounds. */
export function lineAmountMinor(unitPriceMinor: number, quantity: number): number {
  return unitPriceMinor * quantity
}

/** Exact integer sum of minor-unit amounts. */
export function sumMinor(values: number[]): number {
  return values.reduce((total, value) => total + value, 0)
}
