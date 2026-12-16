/**
 * Exports the SpiderMap as it is shown (without the decorative background) to a PNG picture or a one-page PDF.
 * Everything happens in the browser on data the user can already see; nothing is sent anywhere.
 */
import { buildPdf } from './pdf'

/** Style properties copied onto the exported copy, so it looks the same without the page's stylesheet. */
const STYLE_PROPERTIES = [
  'fill',
  'fill-opacity',
  'stroke',
  'stroke-opacity',
  'stroke-width',
  'stroke-dasharray',
  'opacity',
  'font-family',
  'font-size',
  'font-weight',
  'visibility',
  'display',
] as const

/** Pixels per map unit in the export (sharp enough for slides and print). */
const EXPORT_SCALE = 2

/** "spidermap-bank-of-test-2026-12-16.png": safe file name from the organisation and the day. */
export function exportFileName(organization: string, extension: 'png' | 'pdf', day: Date): string {
  const slug =
    organization
      .toLowerCase()
      .normalize('NFKD')
      .replace(/[^a-z0-9]+/g, '-')
      .replace(/^-+|-+$/g, '')
      .slice(0, 40) || 'organization'
  const date = day.toISOString().slice(0, 10)
  return `spidermap-${slug}-${date}.${extension}`
}

/**
 * Browsers report a gradient or filter used by an element as a full address (url("https://site/page#glow")). A
 * picture made from the map cannot load anything outside itself, so keep only the in-picture part: url(#glow).
 */
export function localReference(value: string): string {
  return value.replace(/url\(\s*["']?[^"')#]*#([^"')]+)["']?\s*\)/g, 'url(#$1)')
}

/** A copy of the map with every element's look written onto it and the decorative background removed. */
export function standaloneCopy(svg: SVGSVGElement): SVGSVGElement {
  const copy = svg.cloneNode(true) as SVGSVGElement
  const source = [svg, ...Array.from(svg.querySelectorAll('*'))]
  const target = [copy, ...Array.from(copy.querySelectorAll('*'))]
  source.forEach((element, i) => {
    const computed = window.getComputedStyle(element)
    const out = target[i] as SVGElement
    STYLE_PROPERTIES.forEach((name) => {
      const value = localReference(computed.getPropertyValue(name))
      if (value) out.style.setProperty(name, value)
    })
  })
  copy
    .querySelectorAll('[data-testid="spider-backdrop"], animate, animateMotion')
    .forEach((n) => n.remove())

  const box = svg.viewBox.baseVal
  const background = document.createElementNS('http://www.w3.org/2000/svg', 'rect')
  background.setAttribute('width', String(box.width))
  background.setAttribute('height', String(box.height))
  const card = window.getComputedStyle(svg).getPropertyValue('--card').trim()
  background.setAttribute('fill', card || 'black')
  copy.insertBefore(background, copy.firstChild)
  copy.setAttribute('width', String(box.width))
  copy.setAttribute('height', String(box.height))
  return copy
}

/**
 * The map as a data: address for an <img>. The site's Content-Security-Policy allows images only from itself and
 * data: (not blob:), so this keeps the export working without loosening the policy.
 */
export function svgDataUrl(svgText: string): string {
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(svgText)}`
}

/** Draws the map on a canvas at <EXPORT_SCALE>. */
async function toCanvas(svg: SVGSVGElement): Promise<HTMLCanvasElement> {
  const copy = standaloneCopy(svg)
  const box = svg.viewBox.baseVal
  const image = new Image()
  image.src = svgDataUrl(new XMLSerializer().serializeToString(copy))
  await image.decode()
  const canvas = document.createElement('canvas')
  canvas.width = Math.round(box.width * EXPORT_SCALE)
  canvas.height = Math.round(box.height * EXPORT_SCALE)
  canvas.getContext('2d')?.drawImage(image, 0, 0, canvas.width, canvas.height)
  return canvas
}

function download(blob: Blob, name: string) {
  const url = URL.createObjectURL(blob)
  const link = document.createElement('a')
  link.href = url
  link.download = name
  link.click()
  URL.revokeObjectURL(url)
}

function canvasBlob(canvas: HTMLCanvasElement, type: string, quality?: number): Promise<Blob> {
  return new Promise((resolve, reject) =>
    canvas.toBlob((b) => (b ? resolve(b) : reject(new Error('Export failed'))), type, quality),
  )
}

export async function exportPng(svg: SVGSVGElement, organization: string): Promise<void> {
  const canvas = await toCanvas(svg)
  download(await canvasBlob(canvas, 'image/png'), exportFileName(organization, 'png', new Date()))
}

export async function exportPdf(svg: SVGSVGElement, organization: string): Promise<void> {
  const canvas = await toCanvas(svg)
  const jpeg = new Uint8Array(await (await canvasBlob(canvas, 'image/jpeg', 0.92)).arrayBuffer())
  const day = new Date()
  const title = `SpiderMap - ${organization} - ${day.toLocaleDateString('en-IN', { timeZone: 'Asia/Kolkata' })}`
  const pdf = buildPdf(jpeg, canvas.width, canvas.height, title)
  download(new Blob([pdf], { type: 'application/pdf' }), exportFileName(organization, 'pdf', day))
}
