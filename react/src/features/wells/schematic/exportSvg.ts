/** "Mesa Verde Unit 9 schematic 2026-12-08.svg": letters, digits, spaces, dots, dashes and underscores only. */
export function schematicFileName(leaseName: string, wellNumber: string, asOf: string): string {
  const clean = (text: string) => text.replace(/[^\p{L}\p{N} ._-]+/gu, ' ').replace(/\s+/g, ' ').trim()
  return `${clean(`${leaseName} ${wellNumber}`)} schematic ${clean(asOf)}.svg`
}

/** What makes the drawing work on the page and means nothing in a file. */
const pageOnly = ['role', 'tabindex', 'aria-pressed', 'aria-hidden', 'aria-label', 'class', 'data-kind', 'data-assumed', 'data-muted', 'data-warning', 'data-symbol', 'data-path']

/**
 * The drawing as a file that opens on its own: named, sized, with its colours in the markup and
 * nothing left of the page's behaviour. The drawing on the page is not touched.
 */
export function serializeSvg(svg: SVGSVGElement, title: string): string {
  const copy = svg.cloneNode(true) as SVGSVGElement
  for (const element of [copy, ...copy.querySelectorAll('*')]) {
    pageOnly.forEach((name) => element.removeAttribute(name))
  }

  const [, , width, height] = (svg.getAttribute('viewBox') ?? '0 0 820 1100').split(/\s+/)
  copy.setAttribute('xmlns', 'http://www.w3.org/2000/svg')
  copy.setAttribute('width', width)
  copy.setAttribute('height', height)
  copy.setAttribute('style', 'background:#ffffff')

  const name = svg.ownerDocument.createElementNS('http://www.w3.org/2000/svg', 'title')
  name.textContent = title
  copy.insertBefore(name, copy.firstChild)

  return `<?xml version="1.0" encoding="UTF-8"?>\n${new XMLSerializer().serializeToString(copy)}`
}

/** Hands the browser a file to save. */
export function downloadText(fileName: string, text: string, type: string) {
  const url = URL.createObjectURL(new Blob([text], { type }))
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  document.body.appendChild(link)
  link.click()
  link.remove()
  URL.revokeObjectURL(url)
}
