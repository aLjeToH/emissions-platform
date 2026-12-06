import { describe, expect, it } from 'vitest'
import { formatPercent, formatTonnes, truncate } from './format'

// Intl puts a narrow no-break space between number and unit; compare with plain spaces.
const plain = (text: string) => text.replace(/\s/g, ' ')

describe('format', () => {
  it('shows kilograms as compact tonnes', () => {
    expect(plain(formatTonnes(35_100_000_000))).toBe('35,1 млн т')
    expect(plain(formatTonnes(undefined))).toBe('0 т')
  })

  it('shows percent with one decimal', () => {
    expect(plain(formatPercent(73.9338))).toBe('73,9 %')
  })

  it('truncates long names with an ellipsis', () => {
    expect(truncate('abcdef', 4)).toBe('abc…')
    expect(truncate('abc', 4)).toBe('abc')
  })
})
