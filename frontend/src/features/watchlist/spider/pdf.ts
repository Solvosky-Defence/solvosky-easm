/**
 * A minimal one-page PDF holding one JPEG picture under a title line (pure, unit-tested). Enough for exporting the
 * SpiderMap without a PDF library: the page is A4 landscape and the picture is scaled to fit inside the margins.
 */

const PAGE = { width: 842, height: 595, margin: 28, title: 22 } as const

/** Text the built-in Helvetica can show: printable ASCII only, with PDF's special characters escaped. */
export function pdfText(text: string): string {
  return text
    .normalize('NFKD')
    .replace(/[^\x20-\x7e]/g, '')
    .replace(/[\\()]/g, (c) => `\\${c}`)
}

/** Size and place of a picture of <width> × <height> pixels scaled to fit the page below the title. */
export function fitPicture(width: number, height: number) {
  const roomW = PAGE.width - PAGE.margin * 2
  const roomH = PAGE.height - PAGE.margin * 2 - PAGE.title
  const scale = Math.min(roomW / width, roomH / height)
  const w = width * scale
  const h = height * scale
  return { x: (PAGE.width - w) / 2, y: PAGE.margin, w, h }
}

const ascii = (text: string) => new TextEncoder().encode(text)

/** Builds the PDF file: catalogue, page, title font, the picture and the drawing instructions. */
export function buildPdf(
  jpeg: Uint8Array,
  width: number,
  height: number,
  title: string,
): Uint8Array<ArrayBuffer> {
  const at = fitPicture(width, height)
  const f = (n: number) => n.toFixed(2)
  const content = [
    'BT /F1 13 Tf',
    `${f(PAGE.margin)} ${f(PAGE.height - PAGE.margin - 10)} Td (${pdfText(title)}) Tj ET`,
    `q ${f(at.w)} 0 0 ${f(at.h)} ${f(at.x)} ${f(at.y)} cm /Im1 Do Q`,
  ].join('\n')

  const objects: Uint8Array[][] = [
    [ascii('<< /Type /Catalog /Pages 2 0 R >>')],
    [ascii('<< /Type /Pages /Kids [3 0 R] /Count 1 >>')],
    [
      ascii(
        `<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${PAGE.width} ${PAGE.height}] ` +
          '/Resources << /Font << /F1 6 0 R >> /XObject << /Im1 5 0 R >> >> /Contents 4 0 R >>',
      ),
    ],
    [ascii(`<< /Length ${content.length} >>\nstream\n${content}\nendstream`)],
    [
      ascii(
        `<< /Type /XObject /Subtype /Image /Width ${width} /Height ${height} /ColorSpace /DeviceRGB ` +
          `/BitsPerComponent 8 /Filter /DCTDecode /Length ${jpeg.length} >>\nstream\n`,
      ),
      jpeg,
      ascii('\nendstream'),
    ],
    [ascii('<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>')],
  ]

  const chunks: Uint8Array[] = [
    ascii('%PDF-1.4\n'),
    new Uint8Array([0x25, 0xe2, 0xe3, 0xcf, 0xd3, 0x0a]),
  ]
  let size = chunks.reduce((n, c) => n + c.length, 0)
  const offsets: number[] = []
  objects.forEach((parts, i) => {
    offsets.push(size)
    const piece = [ascii(`${i + 1} 0 obj\n`), ...parts, ascii('\nendobj\n')]
    piece.forEach((p) => {
      chunks.push(p)
      size += p.length
    })
  })

  const xref = [
    'xref',
    `0 ${objects.length + 1}`,
    '0000000000 65535 f ',
    ...offsets.map((o) => `${String(o).padStart(10, '0')} 00000 n `),
    'trailer',
    `<< /Size ${objects.length + 1} /Root 1 0 R >>`,
    'startxref',
    String(size),
    '%%EOF',
  ].join('\n')
  chunks.push(ascii(`${xref}\n`))

  const out = new Uint8Array(chunks.reduce((n, c) => n + c.length, 0))
  let pos = 0
  chunks.forEach((c) => {
    out.set(c, pos)
    pos += c.length
  })
  return out
}
