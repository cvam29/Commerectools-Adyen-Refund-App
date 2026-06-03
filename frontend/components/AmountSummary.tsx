import { formatMoney, type MoneyDto } from '@/lib/money'

/** Displays the server-computed-style refund total. Presentation only. */
export function AmountSummary({ amount }: { amount: MoneyDto }) {
  return (
    <div data-testid="amount-summary" className="amount-summary">
      <span>Refund total:</span> <strong>{formatMoney(amount)}</strong>
    </div>
  )
}
