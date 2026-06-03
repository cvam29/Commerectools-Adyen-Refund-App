import { formatMoney, lineAmountMinor, sumMinor, type MoneyDto } from '@/lib/money'

const usd = (minorUnits: number): MoneyDto => ({ minorUnits, currency: 'USD', fractionDigits: 2 })

describe('money (mirrors the integer-minor-units rule)', () => {
  it('formats a 2-decimal currency', () => {
    expect(formatMoney(usd(1000))).toBe('10.00 USD')
    expect(formatMoney(usd(1234))).toBe('12.34 USD')
    expect(formatMoney(usd(5))).toBe('0.05 USD')
  })

  it('formats a zero-decimal currency without implicit scaling (JPY)', () => {
    expect(formatMoney({ minorUnits: 500, currency: 'JPY', fractionDigits: 0 })).toBe('500 JPY')
  })

  it('formats a three-decimal currency (BHD)', () => {
    expect(formatMoney({ minorUnits: 1234, currency: 'BHD', fractionDigits: 3 })).toBe('1.234 BHD')
  })

  it('multiplies unit price by quantity with integer math (33 x 3 = 99)', () => {
    expect(lineAmountMinor(33, 3)).toBe(99)
  })

  it('sums minor units exactly', () => {
    expect(sumMinor([1000, 250, 33])).toBe(1283)
    expect(sumMinor([])).toBe(0)
  })
})
