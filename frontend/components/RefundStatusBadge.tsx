/** A coloured badge for a refund state (e.g. AwaitingWebhook, Succeeded, Failed, Reconciling). */
export function RefundStatusBadge({ state }: { state: string }) {
  return <span className={`badge badge-${state.toLowerCase()}`}>{state}</span>
}
