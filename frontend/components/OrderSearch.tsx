'use client'

import { useMemo, useState } from 'react'
import Link from 'next/link'
import { formatMoney } from '@/lib/money'
import { newCorrelationId } from '@/lib/correlation'
import { createHttpRefundApiClient, type RefundApiClient } from '@/lib/refund-api-client'
import type { OrderSearchResult } from '@/lib/types'

export interface OrderSearchProps {
  /** Injectable for tests; defaults to the HTTP client. */
  api?: RefundApiClient
}

export function OrderSearch({ api }: OrderSearchProps) {
  const client = useMemo(
    () => api ?? createHttpRefundApiClient(process.env.NEXT_PUBLIC_API_BASE_URL ?? ''),
    [api],
  )

  const [orderNumber, setOrderNumber] = useState('')
  const [email, setEmail] = useState('')
  const [orderId, setOrderId] = useState('')
  const [results, setResults] = useState<OrderSearchResult[] | null>(null)
  const [searching, setSearching] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const hasCriteria = Boolean(orderNumber.trim() || email.trim() || orderId.trim())

  async function search() {
    setError(null)
    setSearching(true)
    const result = await client.searchOrders(
      { orderNumber: orderNumber.trim() || undefined, email: email.trim() || undefined, orderId: orderId.trim() || undefined },
      newCorrelationId(),
    )
    setSearching(false)
    if (result.ok) {
      setResults(result.data)
    } else {
      setError(result.errors[0]?.message ?? 'Search failed.')
    }
  }

  return (
    <section className="order-search">
      <h2>Find an order</h2>
      <div className="search-fields">
        <label>
          Order number
          <input value={orderNumber} onChange={(e) => setOrderNumber(e.target.value)} />
        </label>
        <label>
          Email
          <input value={email} onChange={(e) => setEmail(e.target.value)} />
        </label>
        <label>
          Order ID
          <input value={orderId} onChange={(e) => setOrderId(e.target.value)} />
        </label>
      </div>

      <button type="button" onClick={search} disabled={!hasCriteria || searching}>
        {searching ? 'Searching…' : 'Search'}
      </button>

      {error && <p role="alert" className="error">{error}</p>}

      {results !== null && results.length === 0 && <p>No orders found.</p>}

      {results !== null && results.length > 0 && (
        <ul className="search-results">
          {results.map((order) => (
            <li key={order.orderId}>
              <Link href={`/orders/${order.orderId}`}>
                {order.orderNumber ? `#${order.orderNumber} · ` : ''}{order.orderId}
              </Link>{' '}
              {order.customerEmail && <span>({order.customerEmail})</span>}{' '}
              <span>{formatMoney({ minorUnits: order.totalMinorUnits, currency: order.currency, fractionDigits: order.fractionDigits })}</span>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
