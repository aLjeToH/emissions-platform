/** The same password policy as ASP.NET Core Identity on the server (default options, length 8). */
export const passwordRules: { test: (p: string) => boolean; text: string }[] = [
  { test: (p) => p.length >= 8, text: 'щонайменше 8 символів' },
  { test: (p) => /[a-z]/.test(p), text: 'мала латинська літера' },
  { test: (p) => /[A-Z]/.test(p), text: 'велика латинська літера' },
  { test: (p) => /\d/.test(p), text: 'цифра' },
  { test: (p) => /[^a-zA-Z0-9]/.test(p), text: 'спецсимвол (!, -, # …)' },
]

export function missingPasswordRules(password: string): string[] {
  return passwordRules.filter((rule) => !rule.test(password)).map((rule) => rule.text)
}
