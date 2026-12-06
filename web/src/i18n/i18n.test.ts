import { afterEach, describe, expect, it } from 'vitest'
import { formatTonnes } from '../format'
import i18n, { setLanguage } from '.'

const plain = (s: string) => s.replace(/\s/g, ' ')

describe('language switch', () => {
  afterEach(() => setLanguage('uk'))

  it('changes texts, number format and <html lang>, and remembers the choice', () => {
    expect(i18n.t('nav.facilities')).toBe('Підприємства')

    setLanguage('en')

    expect(i18n.t('nav.facilities')).toBe('Facilities')
    expect(plain(formatTonnes(35_100_000_000))).toBe('35.1M t')
    expect(document.documentElement.lang).toBe('en')
    expect(document.title).toBe('EU Emissions')
    expect(localStorage.getItem('emissions.language')).toBe('en')
  })
})
