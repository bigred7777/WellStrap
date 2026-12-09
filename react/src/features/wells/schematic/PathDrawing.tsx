import { forwardRef, useEffect, useImperativeHandle, useRef, type KeyboardEvent } from 'react'
import type { ComponentSymbol, PlugSymbol } from '@/features/setup/api'
import { num } from '../detail/format'
import type { PathBand, PathLayout, Spot } from './pathLayout'
import { ComponentGlyph, PlugGlyph, SchematicPatterns } from './symbols'

interface Props {
  /** What the drawing is of, for its accessible name: "Wellbore 1 · Original hole, along the path". */
  title: string
  layout: PathLayout
  /** The direction the section view looks along, in degrees, for the bottom axis. */
  sectionAzimuth: number | null
  selectedKey: string | null
  onSelect: (key: string) => void
  /** Asked to zoom by `factor` (below 1 zooms in) about the middle of the depths shown. */
  onZoom?: (factor: number) => void
}

const path = (spots: Spot[], closed = false) => `M${spots.map(([x, y]) => `${x.toFixed(2)},${y.toFixed(2)}`).join(' L')}${closed ? ' Z' : ''}`

function Shape({ band }: { band: PathBand }) {
  const dashed = band.assumed ? '3 2' : undefined
  const walls = band.walls.map((wall, index) => <path key={index} d={path(wall, true)} />)
  const lines = band.lines.map((line, index) => <path key={index} d={path(line)} fill="none" />)

  switch (band.kind) {
    case 'hole':
      return (
        <g stroke="#78716c" strokeWidth={1} strokeDasharray="1 2">
          {lines}
        </g>
      )
    case 'cement':
      return (
        <g fill="url(#schematic-cement)" stroke="#94a3b8" strokeWidth={0.5} strokeDasharray={dashed}>
          {walls}
        </g>
      )
    case 'casing':
    case 'tubing':
      return (
        <g fill={band.kind === 'casing' ? '#334155' : '#0369a1'} stroke="#0f172a" strokeWidth={0.4} strokeDasharray={dashed}>
          {walls}
        </g>
      )
    case 'rods':
      return (
        <g fill="#64748b" stroke="#334155" strokeWidth={0.4} strokeDasharray={dashed}>
          {walls}
        </g>
      )
    case 'component':
    case 'plug': {
      // The same symbol as in the straight view, turned to lie along the hole.
      const glyph = band.glyph!
      const box = { x: -band.halfWidth, y: -glyph.length / 2, width: band.halfWidth * 2, height: glyph.length }
      return (
        <g transform={`translate(${glyph.x.toFixed(2)},${glyph.y.toFixed(2)}) rotate(${(-glyph.angle).toFixed(2)})`} strokeDasharray={dashed}>
          {band.kind === 'component' ? (
            <ComponentGlyph symbol={(band.symbol ?? 0) as ComponentSymbol} {...box} />
          ) : (
            <PlugGlyph symbol={(band.symbol ?? 0) as PlugSymbol} {...box} />
          )}
        </g>
      )
    }
    case 'perforation':
      return (
        <g stroke={band.muted ? '#94a3b8' : '#dc2626'} strokeWidth={1.25}>
          {lines}
        </g>
      )
    case 'formation':
      return (
        <g stroke="#047857" strokeWidth={1} strokeDasharray="4 3">
          {lines}
        </g>
      )
    case 'fluid-level':
      return (
        <g stroke="#0284c7" strokeWidth={1.75}>
          {lines}
        </g>
      )
    case 'depth-mark':
      return (
        <g stroke="#0f172a" strokeWidth={1.5} strokeDasharray={band.key.includes(':td:') ? undefined : '5 3'}>
          {lines}
        </g>
      )
  }
}

/**
 * Paints a path layout: the same records as the straight drawing, laid along the hole in the
 * section view. Every record is a button a keyboard can reach, with the name the straight view
 * gives it; hovering over one shows that name, as there is no room for labels beside a bent hole.
 */
export const PathDrawing = forwardRef<SVGSVGElement, Props>(function PathDrawing({ title, layout, sectionAzimuth, selectedKey, onSelect, onZoom }, ref) {
  const press = (key: string) => (event: KeyboardEvent) => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      onSelect(key)
    }
  }

  const element = useRef<SVGSVGElement>(null)
  useImperativeHandle(ref, () => element.current!, [])

  // Ctrl and the wheel zoom, as in the straight view; the plain wheel still scrolls the page.
  const zoom = useRef(onZoom)
  zoom.current = onZoom
  useEffect(() => {
    const svg = element.current
    if (!svg) {
      return
    }
    const wheel = (event: WheelEvent) => {
      if (!zoom.current || !(event.ctrlKey || event.metaKey) || event.deltaY === 0) {
        return
      }
      event.preventDefault()
      zoom.current(event.deltaY < 0 ? 0.8 : 1.25)
    }
    svg.addEventListener('wheel', wheel, { passive: false })
    return () => svg.removeEventListener('wheel', wheel)
  }, [])

  const { frame } = layout
  const projectedAt = layout.line.projected.at(-1)

  return (
    <svg
      ref={element}
      role="group"
      aria-label={`Schematic of ${title}`}
      viewBox={`0 0 ${layout.width} ${layout.height.toFixed(0)}`}
      className="schematic h-auto w-full select-none bg-white"
      fontFamily="ui-sans-serif, system-ui, sans-serif"
    >
      <SchematicPatterns />

      <g aria-hidden="true" fill="#475569" stroke="#cbd5e1" fontSize={10}>
        {layout.tvdTicks.map((tick) => (
          <g key={tick.value}>
            <line x1={frame.left} x2={frame.right} y1={tick.y} y2={tick.y} strokeWidth={0.5} />
            <text x={frame.left - 5} y={tick.y + 3.5} textAnchor="end" stroke="none">
              {num(tick.value)}
            </text>
          </g>
        ))}
        {layout.sectionTicks.map((tick) => (
          <g key={tick.value}>
            <line x1={tick.x} x2={tick.x} y1={frame.bottom} y2={frame.bottom + 5} stroke="#94a3b8" strokeWidth={0.75} />
            <text x={tick.x} y={frame.bottom + 16} textAnchor="middle" stroke="none">
              {num(tick.value)}
            </text>
          </g>
        ))}
        <line x1={frame.left} x2={frame.right} y1={frame.bottom} y2={frame.bottom} stroke="#94a3b8" strokeWidth={0.75} />
        <text x={(frame.left + frame.right) / 2} y={frame.bottom + 32} textAnchor="middle" stroke="none">
          Vertical section{sectionAzimuth !== null ? ` at ${num(Math.round(sectionAzimuth * 10) / 10)}°` : ''} (ft)
        </text>
        <text x={12} y={(frame.top + frame.bottom) / 2} textAnchor="middle" stroke="none" transform={`rotate(-90 12 ${(frame.top + frame.bottom) / 2})`}>
          True vertical depth (ft)
        </text>
      </g>

      <g aria-hidden="true" fill="none" stroke="#64748b" strokeWidth={0.5}>
        {layout.line.surveyed.length > 1 && <path data-path="survey" d={path(layout.line.surveyed)} strokeDasharray="2 6" />}
        {layout.line.projected.length > 1 && <path data-path="projected" d={path(layout.line.projected)} stroke="#b45309" strokeWidth={1} strokeDasharray="5 4" />}
      </g>

      {layout.bands.map((band) => {
        const selected = band.key === selectedKey
        // A record drawn in several pieces is one button; the other pieces still take a click.
        const first = band.part === 0
        return (
          <g
            key={`${band.key}:${band.part}`}
            role={first ? 'button' : undefined}
            tabIndex={first ? 0 : undefined}
            aria-label={first ? band.name : undefined}
            aria-pressed={first ? selected : undefined}
            aria-hidden={first ? undefined : true}
            data-kind={band.kind}
            data-assumed={band.assumed || undefined}
            data-muted={band.muted || undefined}
            data-warning={band.warning ? true : undefined}
            className="cursor-pointer outline-none focus-visible:opacity-70"
            opacity={band.muted && band.kind !== 'perforation' ? 0.35 : undefined}
            onClick={() => onSelect(band.key)}
            onKeyDown={first ? press(band.key) : undefined}
          >
            <title>{band.name}</title>
            {/* What a click lands on: the whole of the item, not only its thin walls. */}
            <path d={path(band.polygon, true)} fill="#ffffff" fillOpacity={0} stroke="none" />
            <Shape band={band} />
            {selected && <path d={path(band.polygon, true)} fill="#2563eb" fillOpacity={0.12} stroke="#2563eb" strokeWidth={1.5} strokeDasharray="4 2" />}
            {band.warning && first && (
              <circle cx={band.centre[0][0]} cy={band.centre[0][1]} r={4} fill="#fcd34d" stroke="#b45309" strokeWidth={0.75} aria-hidden="true" />
            )}
          </g>
        )
      })}

      <g aria-hidden="true" fontSize={9} fill="#334155">
        {layout.depthTicks.map((tick) => {
          // The figure sits clear of the hole: beside it where it runs down, above it where it runs level.
          const level = Math.abs(tick.angle) > 45
          return (
            <g key={tick.depth}>
              <circle cx={tick.x} cy={tick.y} r={1.6} fill="#0f172a" />
              <text x={level ? tick.x : tick.x + 26} y={level ? tick.y - 24 : tick.y + 3} textAnchor={level ? 'middle' : 'start'}>
                {num(tick.depth)} MD
              </text>
            </g>
          )
        })}
        {layout.projectedFrom !== null && projectedAt && (
          <text x={Math.min(projectedAt[0], frame.right)} y={projectedAt[1] - 38} textAnchor="end" fill="#b45309">
            projected below {num(layout.projectedFrom)} ft
          </text>
        )}
      </g>
    </svg>
  )
})
