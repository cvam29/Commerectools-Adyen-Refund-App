import { render, screen } from '@testing-library/react'

// Phase 0 smoke test: proves the Jest + RTL + jsdom + TSX toolchain is wired.
// Real component tests (RefundComposer, etc.) are authored test-first in Phase 7.
function Hello() {
  return <h1>Refund Platform</h1>
}

describe('frontend toolchain', () => {
  it('renders a component with React Testing Library', () => {
    render(<Hello />)
    expect(
      screen.getByRole('heading', { name: /refund platform/i }),
    ).toBeInTheDocument()
  })
})
