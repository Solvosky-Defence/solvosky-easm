import { describe, expect, it } from 'vitest'
import { buildPdf, fitPicture, pdfText } from './pdf'
import { exportFileName, localReference, svgDataUrl } from './export-map'

const text = (bytes: Uint8Array) => new TextDecoder('latin1').decode(bytes)

describe('map export', () => {
  it('writes a one-page PDF with the picture and a title, and a correct cross-reference table', () => {
    const jpeg = new Uint8Array([0xff, 0xd8, 0xff, 0xd9])
    const pdf = text(buildPdf(jpeg, 2800, 1000, 'SpiderMap - Bank (Test)'))

    expect(pdf.startsWith('%PDF-1.4')).toBe(true)
    expect(pdf.trimEnd().endsWith('%%EOF')).toBe(true)
    expect(pdf).toContain('/Width 2800 /Height 1000')
    expect(pdf).toContain('/Filter /DCTDecode /Length 4')
    expect(pdf).toContain('(SpiderMap - Bank \\(Test\\)) Tj')

    // every object starts exactly where the table says
    const offsets = [...pdf.matchAll(/^(\d{10}) 00000 n $/gm)].map((m) => Number(m[1]))
    expect(offsets).toHaveLength(6)
    offsets.forEach((offset, i) => expect(pdf.slice(offset, offset + 8)).toBe(`${i + 1} 0 obj\n`))
    const start = Number(/startxref\n(\d+)/.exec(pdf)![1])
    expect(pdf.slice(start, start + 4)).toBe('xref')
  })

  it('fits the picture inside the page margins', () => {
    const wide = fitPicture(2800, 1000)
    expect(wide.w).toBeCloseTo(842 - 56)
    expect(wide.y).toBe(28)
    const tall = fitPicture(1000, 2800)
    expect(tall.h).toBeCloseTo(595 - 56 - 22)
  })

  it('keeps PDF text plain and file names safe', () => {
    expect(pdfText('Bänk → Test\\')).toBe('Bank  Test\\\\')
    expect(exportFileName('Bank of Test, Ltd.', 'png', new Date('2026-12-16T08:00:00Z'))).toBe(
      'spidermap-bank-of-test-ltd-2026-12-16.png',
    )
    expect(exportFileName('!!!', 'pdf', new Date('2026-12-16T08:00:00Z'))).toBe(
      'spidermap-organization-2026-12-16.pdf',
    )
  })

  it('loads the map picture from a data: address, which the security policy allows', () => {
    const url = svgDataUrl('<svg xmlns="http://www.w3.org/2000/svg"><text>A & B #1</text></svg>')
    expect(url.startsWith('data:image/svg+xml;charset=utf-8,')).toBe(true)
    expect(url).not.toContain('#') // encoded, or the address would be cut at the hash
    expect(decodeURIComponent(url.split(',')[1]!)).toContain('<text>A & B #1</text>')
  })

  it('keeps gradient and filter references inside the picture', () => {
    expect(localReference('url("https://solvosky.app/app/ops/spider-map#spider-hub-glow")')).toBe(
      'url(#spider-hub-glow)',
    )
    expect(localReference('url(#glow)')).toBe('url(#glow)')
    expect(localReference('rgb(1, 2, 3)')).toBe('rgb(1, 2, 3)')
    expect(localReference('none')).toBe('none')
  })
})
