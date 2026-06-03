'use client'

import { useMemo, useState } from 'react'
import { lineAmountMinor, type MoneyDto } from '@/lib/money'
import { newCorrelationId } from '@/lib/correlation'
import type { ApiError, OrderView, RefundLineInput, RefundMode, RefundStatus } from '@/lib/types'
import { createHttpRefundApiClient, type RefundApiClient } from '@/lib/refund-api-client'
import { AmountSummary } from './AmountSummary'
import { RefundStatusBadge } from './RefundStatusBadge'

const MODES: { value: RefundMode; label: string }[] = [
  { value: 'ItemOnly', label: 'Item only' },
  { value: 'ShippingOnly', label: 'Shipping only' },
  { value: 'FullOrder', label: 'Full order' },
  { value: 'ItemsAndShipping', label: 'Items + shipping' },
]

/** Modes where the operator picks specific line quantities. */
const LINE_MODES: ReadonlySet<RefundMode> = new Set<RefundMode>(['ItemOnly', 'ItemsAndShipping'])

export interface RefundComposerProps {
  order: OrderView
  /** Injectable for tests; defaults to the HTTP client against NEXT_PUBLIC_API_BASE_URL. */
  api?: RefundApiClient
  requestedBy?: string
  /** Optional: associate this refund with a commercetools return item. */
  returnItemId?: string
}

export function RefundComposer({ order, api, requestedBy = 'operator', returnItemId }: RefundComposerProps) {
  const client = useMemo(
    () => api ?? createHttpRefundApiClient(process.env.NEXT_PUBLIC_API_BASE_URL ?? ''),
    [api],
  )
  const [mode, setMode] = useState<RefundMode>('ItemOnly')
  const [quantities, setQuantities] = useState<Record<string, number>>({})
  const [submitting, setSubmitting] = useState(false)
  const [status, setStatus] = useState<RefundStatus | null>(null)
  const [errors, setErrors] = useState<ApiError[]>([])
  const [conflict, setConflict] = useState(false)

  const amountMinor = useMemo(() => computeAmount(order, mode, quantities), [order, mode, quantities])
  const amount: MoneyDto = { minorUnits: amountMinor, currency: order.currency, fractionDigits: order.fractionDigits }

  const refundableMinor = order.paymentRefundable.minorUnits
  const overRefund = amountMinor > refundableMinor
  const canSubmit = !submitting && status === null && amountMinor > 0 && !overRefund

  async function submit() {
    setErrors([])
    setConflict(false)
    setSubmitting(true)

    const lines: RefundLineInput[] = LINE_MODES.has(mode)
      ? order.lines
          .filter((line) => (quantities[line.id] ?? 0) > 0)
          .map((line) => ({ lineItemId: line.id, quantity: quantities[line.id] }))
      : []

    const result = await client.createRefund({
      orderId: order.orderId,
      paymentId: order.paymentId,
      idempotencyKey: newCorrelationId(),
      mode,
      lines,
      currency: { code: order.currency, fractionDigits: order.fractionDigits },
      correlationId: newCorrelationId(),
      requestedBy,
      returnItemId,
    })

    setSubmitting(false)

    if (result.ok) {
      setStatus(result.data)
    } else if (result.status === 409) {
      // Optimistic-lock-aware: the order changed under us — ask the operator to re-check.
      setConflict(true)
    } else {
      setErrors(result.errors)
    }
  }

  return (
    <section className="refund-composer">
      <fieldset>
        <legend>Refund mode</legend>
        {MODES.map((m) => (
          <label key={m.value} className="mode-option">
            <input
              type="radio"
              name="refund-mode"
              value={m.value}
              checked={mode === m.value}
              onChange={() => setMode(m.value)}
            />
            {m.label}
          </label>
        ))}
      </fieldset>

      {LINE_MODES.has(mode) && (
        <fieldset>
          <legend>Lines</legend>
          {order.lines.map((line) => {
            const remaining = line.quantity - line.quantityRefunded
            return (
              <div key={line.id} className="line-row">
                <span>{line.name}</span>
                <input
                  type="number"
                  min={0}
                  max={remaining}
                  aria-label={line.name}
                  value={quantities[line.id] ?? 0}
                  onChange={(e) =>
                    setQuantities((q) => ({ ...q, [line.id]: clamp(Number(e.target.value), 0, remaining) }))
                  }
                />
                <span className="remaining">/ {remaining} remaining</span>
              </div>
            )
          })}
        </fieldset>
      )}

      <AmountSummary amount={amount} />

      {overRefund && (
        <p role="alert" className="error">
          This refund exceeds the refundable balance. The server is the source of truth and will reject it.
        </p>
      )}

      {errors.length > 0 && (
        <ul className="server-errors">
          {errors.map((error, index) => (
            <li key={index}>{error.message}</li>
          ))}
        </ul>
      )}

      {conflict && (
        <p className="conflict">The order changed since you loaded it. Please re-check the refundable amounts and try again.</p>
      )}

      <button type="button" onClick={submit} disabled={!canSubmit}>
        {submitting ? 'Submitting…' : 'Submit refund'}
      </button>

      {status && (
        <div className="refund-result">
          Refund <code>{status.refundId}</code> is <RefundStatusBadge state={status.state} />
        </div>
      )}
    </section>
  )
}

function computeAmount(order: OrderView, mode: RefundMode, quantities: Record<string, number>): number {
  if (mode === 'ShippingOnly') {
    return order.shippingRefundable.minorUnits
  }

  if (mode === 'FullOrder') {
    const items = order.lines.reduce(
      (total, line) => total + lineAmountMinor(line.unitPrice.minorUnits, line.quantity - line.quantityRefunded),
      0,
    )
    return items + order.shippingRefundable.minorUnits
  }

  // ItemOnly or ItemsAndShipping — sum the operator-selected quantities…
  const items = order.lines.reduce(
    (total, line) => total + lineAmountMinor(line.unitPrice.minorUnits, quantities[line.id] ?? 0),
    0,
  )

  // …and add the remaining shipping when the mode includes it.
  return mode === 'ItemsAndShipping' ? items + order.shippingRefundable.minorUnits : items
}

function clamp(value: number, min: number, max: number): number {
  if (Number.isNaN(value)) return min
  return Math.min(Math.max(value, min), max)
}
