import { describe, expect, it } from 'vitest'
import { schematicFileName, serializeSvg } from './exportSvg'

describe('schematic export', () => {
  it('names the file from lease, well number and date, dropping other characters', () => {
    expect(schematicFileName('Mesa Verde Unit', '9', '2026-12-08')).toBe('Mesa Verde Unit 9 schematic 2026-12-08.svg')
    expect(schematicFileName('Smith & Sons "A" #2 / North', '14-H', '2020-01-05')).toBe('Smith Sons A 2 North 14-H schematic 2020-01-05.svg')
    expect(schematicFileName('Cañón  Unit', '1', '2026-12-08')).toBe('Cañón Unit 1 schematic 2026-12-08.svg')
  })

  it('serialises a standalone SVG with its title and styles and without interactive attributes', () => {
    document.body.innerHTML = `
      <svg role="group" aria-label="Schematic of Wellbore 1" viewBox="0 0 820 1100" class="schematic w-full" font-family="sans-serif">
        <g role="button" tabindex="0" aria-label="Production casing, 0 to 8,400 ft" aria-pressed="false" data-kind="casing" class="cursor-pointer">
          <rect x="1" y="2" width="3" height="4" fill="#334155" stroke="#0f172a"></rect>
        </g>
        <g aria-hidden="true" font-size="11"><text x="5" y="6" fill="#1e293b">Total depth 8,600 ft</text></g>
      </svg>`
    const svg = document.querySelector('svg')!

    const text = serializeSvg(svg, 'Mesa Verde Unit # 9, Wellbore 1, as of 2026-12-08')

    expect(text.startsWith('<?xml version="1.0" encoding="UTF-8"?>\n<svg')).toBe(true)
    expect(text).toContain('xmlns="http://www.w3.org/2000/svg"')
    expect(text).toContain('width="820"')
    expect(text).toContain('height="1100"')
    expect(text).toContain('<title>Mesa Verde Unit # 9, Wellbore 1, as of 2026-12-08</title>')
    // Colours and text survive; what only the page needs does not.
    expect(text).toContain('fill="#334155"')
    expect(text).toContain('font-family="sans-serif"')
    expect(text).toContain('Total depth 8,600 ft')
    for (const gone of ['role=', 'tabindex', 'aria-', 'class=', 'data-kind']) {
      expect(text, gone).not.toContain(gone)
    }
    // The drawing on the page is left as it was.
    expect(svg.getAttribute('role')).toBe('group')
    expect(svg.querySelector('g')!.getAttribute('tabindex')).toBe('0')
    expect(svg.querySelector('title')).toBeNull()
  })
})
