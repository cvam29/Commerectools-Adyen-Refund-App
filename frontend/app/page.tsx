import Link from 'next/link'
import { OrderSearch } from '@/components/OrderSearch'

export default function Home() {
  return (
    <main className="container">
      <h1>Commercetools + Adyen Refund Platform</h1>
      <p>A failure-resilient refund console. The server is always the source of truth for money.</p>

      <OrderSearch />

      <ul>
        <li>
          <Link href="/orders/order-1">Open a sample order</Link> — compose item / shipping / full-order refunds
        </li>
        <li>
          <Link href="/ops">Operations</Link> — stuck, failed and reconciling refunds
        </li>
      </ul>
    </main>
  )
}
