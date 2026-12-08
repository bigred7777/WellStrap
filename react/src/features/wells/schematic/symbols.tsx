import { componentSymbols, plugSymbols, type ComponentSymbol, type PlugSymbol } from '@/features/setup/api'

/*
 * The small pictures that stand for downhole equipment. Each is drawn inside the box it is given
 * (x and y are the box's top-left corner) and scales with it. They are our own simple marks, kept
 * plain enough to read at a few pixels tall and in black and white on paper.
 */

interface GlyphProps {
  x: number
  y: number
  width: number
  height: number
}

const body = { fill: '#cbd5e1', stroke: '#334155' }
const dark = { fill: '#334155', stroke: '#1e293b' }
const line = { fill: 'none', stroke: '#1e293b' }

export function ComponentGlyph({ symbol, x, y, width, height }: GlyphProps & { symbol: ComponentSymbol }) {
  const [right, bottom, cx, cy] = [x + width, y + height, x + width / 2, y + height / 2]
  const box = <rect x={x} y={y} width={width} height={height} {...body} strokeWidth={0.75} />

  switch (symbol) {
    case componentSymbols.collar:
      return <rect data-symbol="collar" x={x - 1.5} y={y} width={width + 3} height={height} {...dark} strokeWidth={0.75} />
    case componentSymbols.shoe:
      // A casing shoe: two wedges pointing outwards at the bottom of the string.
      return (
        <g data-symbol="shoe" {...dark} strokeWidth={0.75}>
          <path d={`M${x},${y} L${x - 5},${bottom} L${x + width * 0.2},${bottom} Z`} />
          <path d={`M${right},${y} L${right + 5},${bottom} L${right - width * 0.2},${bottom} Z`} />
        </g>
      )
    case componentSymbols.hanger:
      // Slips biting outwards into the casing it hangs in.
      return (
        <g data-symbol="hanger" strokeWidth={0.75}>
          {box}
          <path d={`M${x},${y} L${x - 5},${cy} L${x},${bottom} Z`} {...dark} />
          <path d={`M${right},${y} L${right + 5},${cy} L${right},${bottom} Z`} {...dark} />
        </g>
      )
    case componentSymbols.packer:
      return (
        <g data-symbol="packer" strokeWidth={0.75}>
          <rect x={x} y={y} width={width} height={height} fill="#1e293b" stroke="#0f172a" />
          <path d={`M${x},${y} L${right},${bottom} M${right},${y} L${x},${bottom}`} fill="none" stroke="#ffffff" />
        </g>
      )
    case componentSymbols.anchor:
      return (
        <g data-symbol="anchor" strokeWidth={0.75}>
          {box}
          <path d={`M${x - 3},${cy} L${x},${y} M${x - 3},${cy} L${x},${bottom} M${right + 3},${cy} L${right},${y} M${right + 3},${cy} L${right},${bottom}`} {...line} />
        </g>
      )
    case componentSymbols.nipple:
      return (
        <g data-symbol="nipple" strokeWidth={0.75}>
          {box}
          <path d={`M${x},${cy} L${right},${cy}`} {...line} />
        </g>
      )
    case componentSymbols.pump:
      return (
        <g data-symbol="pump" strokeWidth={0.75}>
          <rect x={x} y={y} width={width} height={height} fill="#fde68a" stroke="#1e293b" />
          <circle cx={cx} cy={bottom - Math.min(width, height) / 2} r={Math.max(1, Math.min(width, height) / 3)} {...dark} />
        </g>
      )
    case componentSymbols.espPump:
      return (
        <g data-symbol="esp-pump" strokeWidth={0.75}>
          <rect x={x} y={y} width={width} height={height} fill="#fde68a" stroke="#1e293b" />
          <path d={`M${x},${y + height / 3} L${right},${y + height / 3} M${x},${y + (2 * height) / 3} L${right},${y + (2 * height) / 3}`} {...line} />
        </g>
      )
    case componentSymbols.espMotor:
      return (
        <g data-symbol="esp-motor" strokeWidth={0.75}>
          <rect x={x} y={y} width={width} height={height} fill="#fbbf24" stroke="#1e293b" />
          <path d={`M${cx},${y} L${cx},${bottom}`} {...line} />
        </g>
      )
    case componentSymbols.gasSeparator:
      return (
        <g data-symbol="gas-separator" strokeWidth={0.75}>
          {box}
          <circle cx={cx} cy={cy} r={Math.max(0.8, Math.min(width, height) / 5)} fill="#ffffff" stroke="#1e293b" />
        </g>
      )
    case componentSymbols.sinkerBar:
      return <rect data-symbol="sinker-bar" x={x} y={y} width={width} height={height} fill="#0f172a" stroke="#0f172a" strokeWidth={0.75} />
    case componentSymbols.polishedRod:
      return <rect data-symbol="polished-rod" x={x} y={y} width={width} height={height} fill="#ffffff" stroke="#1e293b" strokeWidth={0.75} />
    case componentSymbols.crossover:
      return (
        <path
          data-symbol="crossover"
          d={`M${x},${y} L${right},${y} L${right - width * 0.2},${bottom} L${x + width * 0.2},${bottom} Z`}
          {...body}
          strokeWidth={0.75}
        />
      )
    case componentSymbols.pipe:
      return <rect data-symbol="pipe" x={x} y={y} width={width} height={height} {...dark} strokeWidth={0.75} />
    case componentSymbols.generic:
    default:
      return <rect data-symbol="generic" x={x} y={y} width={width} height={height} fill="#ffffff" stroke="#334155" strokeWidth={0.75} />
  }
}

export function PlugGlyph({ symbol, x, y, width, height }: GlyphProps & { symbol: PlugSymbol }) {
  const [right, bottom, cx] = [x + width, y + height, x + width / 2]

  switch (symbol) {
    case plugSymbols.cementPlug:
      return <rect data-symbol="cement-plug" x={x} y={y} width={width} height={height} fill="url(#schematic-cement)" stroke="#475569" strokeWidth={0.75} />
    case plugSymbols.bridgePlug:
      return (
        <g data-symbol="bridge-plug" strokeWidth={0.75}>
          <rect x={x} y={y} width={width} height={height} fill="#1e293b" stroke="#0f172a" />
          <path d={`M${x},${y} L${right},${bottom} M${right},${y} L${x},${bottom}`} fill="none" stroke="#ffffff" />
        </g>
      )
    case plugSymbols.retainer:
      return (
        <g data-symbol="retainer" strokeWidth={0.75}>
          <rect x={x} y={y} width={width} height={height} fill="#334155" stroke="#0f172a" />
          <rect x={cx - width * 0.1} y={y} width={width * 0.2} height={height} fill="#ffffff" stroke="none" />
        </g>
      )
    case plugSymbols.packer:
      return (
        <g data-symbol="plug-packer" strokeWidth={0.75}>
          <rect x={x} y={y} width={width} height={height} fill="#475569" stroke="#0f172a" />
          <path d={`M${x},${y} L${right},${bottom}`} fill="none" stroke="#ffffff" />
        </g>
      )
    case plugSymbols.fish:
      // Something lost in the hole: deliberately ragged.
      return (
        <path
          data-symbol="fish"
          d={`M${x},${y + height * 0.3} L${x + width * 0.35},${y} L${x + width * 0.55},${y + height * 0.4} L${right},${y + height * 0.15} L${right - width * 0.15},${bottom} L${x + width * 0.2},${bottom - height * 0.2} Z`}
          fill="#fecaca" stroke="#991b1b"
          strokeWidth={0.75}
        />
      )
    case plugSymbols.fill:
      return <rect data-symbol="fill" x={x} y={y} width={width} height={height} fill="url(#schematic-fill)" stroke="#b45309" strokeWidth={0.75} />
    case plugSymbols.generic:
    default:
      return <rect data-symbol="plug-generic" x={x} y={y} width={width} height={height} fill="#94a3b8" stroke="#1e293b" strokeWidth={0.75} />
  }
}

/** The hatches the cement and fill use. Rendered once, inside the drawing. */
export function SchematicPatterns() {
  return (
    <defs>
      <pattern id="schematic-cement" width={5} height={5} patternUnits="userSpaceOnUse" patternTransform="rotate(45)">
        <rect width={5} height={5} fill="#e2e8f0" />
        <line x1={0} y1={0} x2={0} y2={5} stroke="#64748b" strokeWidth={1.2} />
      </pattern>
      <pattern id="schematic-fill" width={4} height={4} patternUnits="userSpaceOnUse">
        <rect width={4} height={4} fill="#fef3c7" />
        <circle cx={1} cy={1} r={0.7} fill="#b45309" />
      </pattern>
    </defs>
  )
}
