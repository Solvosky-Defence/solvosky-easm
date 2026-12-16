/** Shown when the trends could not be loaded (for example while the API is being updated). */
export function ChartUnavailable() {
  return (
    <div className="grid h-[230px] place-items-center rounded-lg border border-dashed border-border px-4 text-center text-xs text-muted-foreground">
      This chart could not be loaded. Refresh the page in a moment.
    </div>
  )
}
