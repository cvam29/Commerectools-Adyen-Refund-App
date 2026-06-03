import Link from 'next/link'

export default function Home() {
  return (
    <main className="container">
      <h1>Commercetools + Adyen Refund Platform</h1>
      <p>A failure-resilient refund console. The server is always the source of truth for money.</p>
      <ul>
        <li>
          <Link href="/orders/order-1">Refund an order</Link> — compose item / shipping / full-order refunds
        </li>
        <li>
          <Link href="/ops">Operations</Link> — stuck, failed and reconciling refunds
        </li>
      </ul>
    </main>
  )
}
