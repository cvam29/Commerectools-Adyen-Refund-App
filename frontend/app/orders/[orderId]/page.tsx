import { RefundComposer } from '@/components/RefundComposer'
import type { OrderView } from '@/lib/types'

// Demo order data. In production this is fetched from a backend order-view endpoint (a thin
// projection of the commercetools Order + Payment); the refund amounts shown are always the
// server-computed refundable values.
function sampleOrder(orderId: string): OrderView {
  return {
    orderId,
    paymentId: `pay-${orderId}`,
    currency: 'USD',
    fractionDigits: 2,
    lines: [
      { id: 'L1', name: 'Aurora Desk Lamp', unitPrice: { minorUnits: 4500, currency: 'USD', fractionDigits: 2 }, quantity: 2, quantityRefunded: 0 },
      { id: 'L2', name: 'Walnut Monitor Riser', unitPrice: { minorUnits: 2999, currency: 'USD', fractionDigits: 2 }, quantity: 1, quantityRefunded: 0 },
    ],
    shippingRefundable: { minorUnits: 1200, currency: 'USD', fractionDigits: 2 },
    paymentRefundable: { minorUnits: 13199, currency: 'USD', fractionDigits: 2 },
    returns: [
      { returnItemId: 'ret-1', lineItemId: 'L2', quantity: 1, shipmentState: 'Returned', paymentState: 'NonRefundable' },
    ],
  }
}

export default async function OrderPage({ params }: { params: Promise<{ orderId: string }> }) {
  const { orderId } = await params
  const order = sampleOrder(orderId)

  return (
    <main className="container">
      <h1>Refund order {orderId}</h1>

      {order.returns && order.returns.length > 0 && (
        <section className="returns">
          <h2>Returns</h2>
          <ul className="ops-list">
            {order.returns.map((ret) => (
              <li key={ret.returnItemId}>
                <code>{ret.returnItemId}</code> — line {ret.lineItemId} ×{ret.quantity}
                {ret.paymentState && <span> · payment: {ret.paymentState}</span>}
              </li>
            ))}
          </ul>
        </section>
      )}

      <RefundComposer order={order} />
    </main>
  )
}
