import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { RefundComposer } from '@/components/RefundComposer'
import type { ApiResult, OrderView, RefundStatus } from '@/lib/types'
import type { RefundApiClient } from '@/lib/refund-api-client'

function makeOrder(overrides: Partial<OrderView> = {}): OrderView {
  return {
    orderId: 'order-1',
    paymentId: 'pay-1',
    currency: 'USD',
    fractionDigits: 2,
    lines: [
      { id: 'L1', name: 'Widget', unitPrice: { minorUnits: 500, currency: 'USD', fractionDigits: 2 }, quantity: 3, quantityRefunded: 0 },
      { id: 'L2', name: 'Gadget', unitPrice: { minorUnits: 250, currency: 'USD', fractionDigits: 2 }, quantity: 2, quantityRefunded: 0 },
    ],
    shippingRefundable: { minorUnits: 800, currency: 'USD', fractionDigits: 2 },
    paymentRefundable: { minorUnits: 5000, currency: 'USD', fractionDigits: 2 },
    ...overrides,
  }
}

function makeApi(createResult: ApiResult<RefundStatus>): RefundApiClient {
  return {
    createRefund: jest.fn().mockResolvedValue(createResult),
    getRefundStatus: jest.fn(),
    listStuckRefunds: jest.fn(),
    searchOrders: jest.fn(),
  }
}

const accepted: ApiResult<RefundStatus> = {
  ok: true,
  data: {
    refundId: 'r1', orderId: 'order-1', state: 'AwaitingWebhook',
    amountMinorUnits: 1000, currency: 'USD', correlationId: 'c1',
  },
}

describe('RefundComposer', () => {
  it('offers the four refund modes', () => {
    render(<RefundComposer order={makeOrder()} api={makeApi(accepted)} />)

    expect(screen.getByRole('radio', { name: /item only/i })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: /shipping only/i })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: /full order/i })).toBeInTheDocument()
    expect(screen.getByRole('radio', { name: /items \+ shipping/i })).toBeInTheDocument()
  })

  it('computes items + shipping from the selected lines plus shipping refundable', async () => {
    const user = userEvent.setup()
    const api = makeApi(accepted)
    render(<RefundComposer order={makeOrder()} api={api} />)

    await user.click(screen.getByRole('radio', { name: /items \+ shipping/i }))
    const widgetQty = screen.getByRole('spinbutton', { name: /Widget/i })
    await user.clear(widgetQty)
    await user.type(widgetQty, '2')

    // 500 × 2 (items) + 800 (shipping refundable) = 1800
    expect(screen.getByTestId('amount-summary')).toHaveTextContent('18.00 USD')

    await user.click(screen.getByRole('button', { name: /submit refund/i }))
    expect(api.createRefund).toHaveBeenCalledTimes(1)
    expect(api.createRefund).toHaveBeenCalledWith(
      expect.objectContaining({ mode: 'ItemsAndShipping', lines: [{ lineItemId: 'L1', quantity: 2 }] }),
    )
  })

  it('shows a live amount summary from the selected lines', async () => {
    const user = userEvent.setup()
    render(<RefundComposer order={makeOrder()} api={makeApi(accepted)} />)

    await user.click(screen.getByRole('radio', { name: /item only/i }))
    const widgetQty = screen.getByRole('spinbutton', { name: /Widget/i })
    await user.clear(widgetQty)
    await user.type(widgetQty, '2')

    expect(screen.getByTestId('amount-summary')).toHaveTextContent('10.00 USD') // 500 × 2
  })

  it('blocks over-refund and disables submit (server stays source of truth)', async () => {
    const user = userEvent.setup()
    render(
      <RefundComposer
        order={makeOrder({ paymentRefundable: { minorUnits: 700, currency: 'USD', fractionDigits: 2 } })}
        api={makeApi(accepted)}
      />,
    )

    await user.click(screen.getByRole('radio', { name: /item only/i }))
    const widgetQty = screen.getByRole('spinbutton', { name: /Widget/i })
    await user.clear(widgetQty)
    await user.type(widgetQty, '2') // 1000 > 700 refundable

    expect(screen.getByRole('alert')).toHaveTextContent(/exceeds the refundable/i)
    expect(screen.getByRole('button', { name: /submit refund/i })).toBeDisabled()
  })

  it('computes shipping-only from the server-computed shipping refundable', async () => {
    const user = userEvent.setup()
    render(<RefundComposer order={makeOrder()} api={makeApi(accepted)} />)

    await user.click(screen.getByRole('radio', { name: /shipping only/i }))

    expect(screen.getByTestId('amount-summary')).toHaveTextContent('8.00 USD')
  })

  it('submits and shows the returned status', async () => {
    const user = userEvent.setup()
    const api = makeApi(accepted)
    render(<RefundComposer order={makeOrder()} api={api} />)

    await user.click(screen.getByRole('radio', { name: /full order/i }))
    await user.click(screen.getByRole('button', { name: /submit refund/i }))

    expect(api.createRefund).toHaveBeenCalledTimes(1)
    expect(await screen.findByText(/AwaitingWebhook/i)).toBeInTheDocument()
  })

  it('surfaces server validation errors verbatim', async () => {
    const user = userEvent.setup()
    const api = makeApi({ ok: false, status: 422, errors: [{ code: 'ExceedsRefundable', message: 'Refund exceeds the refundable balance.' }] })
    render(<RefundComposer order={makeOrder()} api={api} />)

    await user.click(screen.getByRole('radio', { name: /full order/i }))
    await user.click(screen.getByRole('button', { name: /submit refund/i }))

    expect(await screen.findByText('Refund exceeds the refundable balance.')).toBeInTheDocument()
  })

  it('asks the operator to re-check on a 409 version conflict', async () => {
    const user = userEvent.setup()
    const api = makeApi({ ok: false, status: 409, errors: [{ code: 'Conflict', message: 'version conflict' }] })
    render(<RefundComposer order={makeOrder()} api={api} />)

    await user.click(screen.getByRole('radio', { name: /full order/i }))
    await user.click(screen.getByRole('button', { name: /submit refund/i }))

    expect(await screen.findByText(/changed.*re-?check/i)).toBeInTheDocument()
  })
})
