import type { TFunction } from 'i18next'

/**
 * A stand-in for i18next's `t` in unit tests: it returns the translation key, so a test can check
 * which message a rule gave without depending on the wording.
 */
export const t = ((key: string) => key) as unknown as TFunction

/** The messages of a failed zod parse, keyed by field path (`specifications.1.key`). */
export function messagesByPath(issues: readonly { path: PropertyKey[]; message: string }[]) {
  const result: Record<string, string[]> = {}
  for (const issue of issues) {
    const path = issue.path.map(String).join('.')
    ;(result[path] ??= []).push(issue.message)
  }
  return result
}
