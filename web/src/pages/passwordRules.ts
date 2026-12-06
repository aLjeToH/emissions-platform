import i18n from '../i18n'

type RuleKey = 'length' | 'lower' | 'upper' | 'digit' | 'symbol'

/** The same password policy as ASP.NET Core Identity on the server (default options, length 8). */
const passwordRules: { key: RuleKey; test: (p: string) => boolean }[] = [
  { key: 'length', test: (p) => p.length >= 8 },
  { key: 'lower', test: (p) => /[a-z]/.test(p) },
  { key: 'upper', test: (p) => /[A-Z]/.test(p) },
  { key: 'digit', test: (p) => /\d/.test(p) },
  { key: 'symbol', test: (p) => /[^a-zA-Z0-9]/.test(p) },
]

/** Texts of the rules the password does not meet yet, in the current language. */
export function missingPasswordRules(password: string): string[] {
  return passwordRules.filter((rule) => !rule.test(password)).map((rule) => i18n.t(`auth.rules.${rule.key}`))
}
