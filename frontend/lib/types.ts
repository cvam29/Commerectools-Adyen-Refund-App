import type { MoneyDto } from './money'

export type RefundMode = 'ItemOnly' | 'ShippingOnly' | 'FullOrder'

export interface OrderLineView {
  id: string
  name: string
  unitPrice: MoneyDto
  quantity: number
  quantityRefunded: number
}

export interface OrderView {
  orderId: string
  paymentId: string
  currency: string
  fractionDigits: number
  lines: OrderLineView[]
  /** Server-computed refundable shipping. */
  shippingRefundable: MoneyDto
  /** Server-computed refundable balance on the payment (captured − refunded). */
  paymentRefundable: MoneyDto
}

export interface RefundLineInput {
  lineItemId: string
  quantity: number
}

export interface CreateRefundRequest {
  orderId: string
  paymentId: string
  idempotencyKey: string
  mode: RefundMode
  lines: RefundLineInput[]
  currency: { code: string; fractionDigits: number }
  correlationId: string
  requestedBy: string
}

export interface RefundStatus {
  refundId: string
  orderId: string
  state: string
  amountMinorUnits: number
  currency: string
  gatewayReference?: string | null
  errorCode?: string | null
  errorMessage?: string | null
  correlationId: string
}

export interface ApiError {
  code: string
  message: string
}

export type ApiResult<T> =
  | { ok: true; data: T }
  | { ok: false; status: number; errors: ApiError[] }
