const compact = new Intl.NumberFormat('uk-UA', { notation: 'compact', maximumFractionDigits: 1 })
const percent = new Intl.NumberFormat('uk-UA', { maximumFractionDigits: 1 })

/** Releases come in kilograms; people read tonnes better: 35 100 000 000 kg → "35,1 млрд т". */
export function formatTonnes(kg: number | undefined): string {
  return `${compact.format((kg ?? 0) / 1000)} т`
}

export function formatPercent(value: number | undefined): string {
  return `${percent.format(value ?? 0)} %`
}

export function truncate(text: string, max: number): string {
  return text.length > max ? `${text.slice(0, max - 1)}…` : text
}
