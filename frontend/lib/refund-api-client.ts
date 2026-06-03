import type { ApiResult, CreateRefundRequest, OrderSearchCriteria, OrderSearchResult, RefundStatus } from './types'

/**
 * Talks to the refund API. The correlation id is sent on every request so one id flows
 * through the whole pipeline. The server is the source of truth — the client never decides
 * money outcomes, only displays and guards.
 */
export interface RefundApiClient {
  createRefund(request: CreateRefundRequest): Promise<ApiResult<RefundStatus>>
  getRefundStatus(refundId: string, correlationId: string): Promise<ApiResult<RefundStatus>>
  listStuckRefunds(correlationId: string): Promise<ApiResult<RefundStatus[]>>
  searchOrders(criteria: OrderSearchCriteria, correlationId: string): Promise<ApiResult<OrderSearchResult[]>>
}

export function createHttpRefundApiClient(baseUrl: string): RefundApiClient {
  const base = baseUrl.replace(/\/$/, '')

  async function parse<T>(response: Response): Promise<ApiResult<T>> {
    if (response.ok) {
      return { ok: true, data: (await response.json()) as T }
    }

    let errors = [{ code: 'Error', message: response.statusText }]
    try {
      const body = await response.json()
      if (Array.isArray(body?.errors)) {
        errors = body.errors
      } else if (body?.error) {
        errors = [{ code: 'Error', message: String(body.error) }]
      }
    } catch {
      // non-JSON error body — keep the status text
    }
    return { ok: false, status: response.status, errors }
  }

  return {
    async createRefund(request) {
      const response = await fetch(`${base}/api/refunds`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'X-Correlation-Id': request.correlationId },
        body: JSON.stringify(request),
      })
      return parse<RefundStatus>(response)
    },

    async getRefundStatus(refundId, correlationId) {
      const response = await fetch(`${base}/api/refunds/${encodeURIComponent(refundId)}`, {
        headers: { 'X-Correlation-Id': correlationId },
      })
      return parse<RefundStatus>(response)
    },

    async listStuckRefunds(correlationId) {
      const response = await fetch(`${base}/api/refunds/ops/stuck`, {
        headers: { 'X-Correlation-Id': correlationId },
      })
      return parse<RefundStatus[]>(response)
    },

    async searchOrders(criteria, correlationId) {
      const params = new URLSearchParams()
      if (criteria.orderId) params.set('orderId', criteria.orderId)
      if (criteria.orderNumber) params.set('orderNumber', criteria.orderNumber)
      if (criteria.email) params.set('email', criteria.email)
      const response = await fetch(`${base}/api/orders/search?${params.toString()}`, {
        headers: { 'X-Correlation-Id': correlationId },
      })
      return parse<OrderSearchResult[]>(response)
    },
  }
}
