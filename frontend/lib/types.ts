import type { MoneyDto } from './money'

export type RefundMode = 'ItemOnly' | 'ShippingOnly' | 'FullOrder' | 'ItemsAndShipping'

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
  /** Return items recorded against the order (commercetools returnInfo). */
  returns?: ReturnItem[]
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
  /** Optional: the return item this refund settles. */
  returnItemId?: string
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

export interface OrderSearchResult {
  orderId: string
  orderNumber?: string | null
  customerEmail?: string | null
  totalMinorUnits: number
  currency: string
  fractionDigits: number
}

export interface OrderSearchCriteria {
  orderId?: string
  orderNumber?: string
  email?: string
}

export interface ReturnItem {
  returnItemId: string
  lineItemId: string
  quantity: number
  shipmentState?: string | null
  paymentState?: string | null
}

export interface ApiError {
  code: string
  message: string
}

export type ApiResult<T> =
  | { ok: true; data: T }
  | { ok: false; status: number; errors: ApiError[] }
