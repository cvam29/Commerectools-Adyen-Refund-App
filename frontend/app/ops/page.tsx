'use client'

import { useEffect, useState } from 'react'
import { createHttpRefundApiClient } from '@/lib/refund-api-client'
import { newCorrelationId } from '@/lib/correlation'
import { RefundStatusBadge } from '@/components/RefundStatusBadge'
import { formatMoney } from '@/lib/money'
import type { RefundStatus } from '@/lib/types'

// Read-only operations view: stuck / failed / reconciling refunds. No client-side money math
// is authoritative here — amounts come straight from the server.
export default function OpsPage() {
  const [refunds, setRefunds] = useState<RefundStatus[]>([])
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    const api = createHttpRefundApiClient(process.env.NEXT_PUBLIC_API_BASE_URL ?? '')
    api
      .listStuckRefunds(newCorrelationId())
      .then((result) => {
        if (result.ok) {
          setRefunds(result.data)
        } else {
          setError(result.errors[0]?.message ?? 'Failed to load stuck refunds.')
        }
      })
      .catch(() => setError('Failed to load stuck refunds.'))
      .finally(() => setLoading(false))
  }, [])

  return (
    <main className="container">
      <h1>Operations — stuck &amp; failed refunds</h1>
      {loading && <p>Loading…</p>}
      {error && <p role="alert">{error}</p>}
      {!loading && !error && refunds.length === 0 && <p>No stuck refunds.</p>}
      <ul className="ops-list">
        {refunds.map((refund) => (
          <li key={refund.refundId}>
            <code>{refund.refundId}</code> <RefundStatusBadge state={refund.state} />{' '}
            <span>{formatMoney({ minorUnits: refund.amountMinorUnits, currency: refund.currency, fractionDigits: 2 })}</span>
            {refund.errorMessage && <em> — {refund.errorMessage}</em>}
          </li>
        ))}
      </ul>
    </main>
  )
}
