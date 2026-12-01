/** Cell value as display text: arrays joined, empty values as an em dash. Never HTML. */
export function asText(value: unknown): string {
  if (Array.isArray(value)) return value.join(', ')
  if (value === undefined || value === null || value === '') return '—'
  return String(value)
}
