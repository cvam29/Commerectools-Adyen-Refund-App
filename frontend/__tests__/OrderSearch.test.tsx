import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { OrderSearch } from '@/components/OrderSearch'
import type { ApiResult, OrderSearchResult } from '@/lib/types'
import type { RefundApiClient } from '@/lib/refund-api-client'

function makeApi(result: ApiResult<OrderSearchResult[]>): RefundApiClient {
  return {
    createRefund: jest.fn(),
    getRefundStatus: jest.fn(),
    listStuckRefunds: jest.fn(),
    searchOrders: jest.fn().mockResolvedValue(result),
  }
}

const oneMatch: ApiResult<OrderSearchResult[]> = {
  ok: true,
  data: [{ orderId: 'order-1', orderNumber: '1001', customerEmail: 'a@b.com', totalMinorUnits: 5000, currency: 'USD', fractionDigits: 2 }],
}

describe('OrderSearch', () => {
  it('offers lookup by order number, email and order id', () => {
    render(<OrderSearch api={makeApi(oneMatch)} />)

    expect(screen.getByRole('textbox', { name: /order number/i })).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /email/i })).toBeInTheDocument()
    expect(screen.getByRole('textbox', { name: /order id/i })).toBeInTheDocument()
  })

  it('searches and links to the matched order', async () => {
    const user = userEvent.setup()
    const api = makeApi(oneMatch)
    render(<OrderSearch api={api} />)

    await user.type(screen.getByRole('textbox', { name: /order number/i }), '1001')
    await user.click(screen.getByRole('button', { name: /search/i }))

    expect(api.searchOrders).toHaveBeenCalledWith(expect.objectContaining({ orderNumber: '1001' }), expect.any(String))
    const link = await screen.findByRole('link', { name: /order-1/i })
    expect(link).toHaveAttribute('href', '/orders/order-1')
  })

  it('reports when no orders match', async () => {
    const user = userEvent.setup()
    render(<OrderSearch api={makeApi({ ok: true, data: [] })} />)

    await user.type(screen.getByRole('textbox', { name: /email/i }), 'nobody@example.com')
    await user.click(screen.getByRole('button', { name: /search/i }))

    expect(await screen.findByText(/no orders found/i)).toBeInTheDocument()
  })
})
