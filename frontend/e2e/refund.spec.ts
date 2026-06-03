import { expect, test } from '@playwright/test'

// The backend is mocked at the network boundary so the E2E exercises the real UI flow
// (mode toggle → submit → status) without a live .NET host.

test('happy path: a full-order refund submits and shows AwaitingWebhook', async ({ page }) => {
  await page.route('**/api/refunds', async (route) => {
    await route.fulfill({
      status: 202,
      contentType: 'application/json',
      body: JSON.stringify({
        refundId: 'r-e2e-1',
        orderId: 'order-1',
        state: 'AwaitingWebhook',
        amountMinorUnits: 13199,
        currency: 'USD',
        correlationId: 'corr-e2e-1',
      }),
    })
  })

  await page.goto('/orders/order-1')
  await page.getByRole('radio', { name: /full order/i }).check()
  await page.getByRole('button', { name: /submit refund/i }).click()

  await expect(page.getByText(/AwaitingWebhook/i)).toBeVisible()
})

test('failure path: a server rejection is shown verbatim', async ({ page }) => {
  await page.route('**/api/refunds', async (route) => {
    await route.fulfill({
      status: 422,
      contentType: 'application/json',
      body: JSON.stringify({ errors: [{ code: 'NothingToRefund', message: 'Nothing remains to refund on this payment.' }] }),
    })
  })

  await page.goto('/orders/order-1')
  await page.getByRole('radio', { name: /full order/i }).check()
  await page.getByRole('button', { name: /submit refund/i }).click()

  await expect(page.getByText('Nothing remains to refund on this payment.')).toBeVisible()
})
