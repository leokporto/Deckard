/// <reference types="node" />
import { readFileSync } from 'node:fs'
import { describe, expect, it } from 'vitest'

// Read from disk (Vitest runs from the npm root, web/src): its CSS pipeline turns CSS imports, even ?raw,
// into an empty string, and under jsdom import.meta.url is not a file URL.
const css = readFileSync('src/index.css', 'utf8')

/**
 * WCAG AA (4.5:1) for every text/background pair of research R4, in both themes (SC-002), and no pure
 * white in Off-white (SC-007). Reads the real tokens of index.css, so a later token change that breaks
 * contrast fails here.
 */

function tokensOf(selector: string): Record<string, string> {
  const start = css.indexOf(`${selector} {`)
  if (start < 0) throw new Error(`Block ${selector} not found in index.css`)
  const block = css.slice(start, css.indexOf('}', start))
  const tokens: Record<string, string> = {}
  for (const match of block.matchAll(/--([\w-]+):\s*([^;]+);/g)) tokens[match[1]] = match[2].trim()
  return tokens
}

/** oklch(L C H) → linear sRGB, clipped to [0, 1] (CSS Color 4 conversion via OKLab and LMS). */
function linearRgb(value: string): [number, number, number] {
  const match = /^oklch\(\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*\)$/.exec(value)
  if (!match) throw new Error(`Not a plain oklch() color: ${value}`)
  const [l, c, h] = match.slice(1).map(Number)
  const a = c * Math.cos((h * Math.PI) / 180)
  const b = c * Math.sin((h * Math.PI) / 180)
  const lp = (l + 0.3963377774 * a + 0.2158037573 * b) ** 3
  const mp = (l - 0.1055613458 * a - 0.0638541728 * b) ** 3
  const sp = (l - 0.0894841775 * a - 1.291485548 * b) ** 3
  const clip = (x: number) => Math.min(1, Math.max(0, x))
  return [
    clip(4.0767416621 * lp - 3.3077115913 * mp + 0.2309699292 * sp),
    clip(-1.2684380046 * lp + 2.6097574011 * mp - 0.3413193965 * sp),
    clip(-0.0041960863 * lp - 0.7034186147 * mp + 1.707614701 * sp),
  ]
}

function luminance(value: string): number {
  const [r, g, b] = linearRgb(value)
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}

function contrast(foreground: string, background: string): number {
  const [light, dark] = [luminance(foreground), luminance(background)].sort((x, y) => y - x)
  return (light + 0.05) / (dark + 0.05)
}

// Research R4, "Contraste conferido": [text, background].
const pairs: [string, string][] = [
  ['foreground', 'background'],
  ['foreground', 'card'],
  ['popover-foreground', 'popover'],
  ['foreground', 'muted'],
  ['secondary-foreground', 'secondary'],
  ['accent-foreground', 'accent'],
  ['muted-foreground', 'background'],
  ['muted-foreground', 'card'],
  ['muted-foreground', 'muted'],
  ['primary-foreground', 'primary'],
  ['primary', 'background'],
  ['destructive', 'background'],
  ['destructive', 'card'],
  ['destructive', 'destructive-soft'],
  ['background', 'destructive'],
  ['warning', 'warning-soft'],
  ['warning', 'background'],
  ['warning', 'card'],
]

describe.each([
  ['Off-white', ':root'],
  ['Nord', '.dark'],
])('%s contrast', (_theme, selector) => {
  const tokens = tokensOf(selector)

  it.each(pairs)('%s on %s is at least 4.5:1', (text, background) => {
    expect(tokens[text], `--${text}`).toBeDefined()
    expect(tokens[background], `--${background}`).toBeDefined()
    expect(contrast(tokens[text], tokens[background])).toBeGreaterThanOrEqual(4.5)
  })
})

describe('Off-white', () => {
  it('has no pure white token', () => {
    const white = Object.entries(tokensOf(':root')).filter(([, value]) => /^oklch\(\s*1\s+0\s+0\s*\)$/.test(value))
    expect(white).toEqual([])
  })
})
