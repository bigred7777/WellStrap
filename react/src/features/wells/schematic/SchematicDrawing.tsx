import { forwardRef, useEffect, useImperativeHandle, useRef, type KeyboardEvent, type PointerEvent } from 'react'
import type { ComponentSymbol, PlugSymbol } from '@/features/setup/api'
import { num } from '../detail/format'
import type { SchematicItem, SchematicLayout } from './layout'
import { ComponentGlyph, PlugGlyph, SchematicPatterns } from './symbols'

interface Props {
  /** What the drawing is of, for its accessible name: "Wellbore 1 · Original hole". */
  title: string
  layout: SchematicLayout
  selectedKey: string | null
  onSelect: (key: string) => void
  /** Asked to zoom by `factor` (below 1 zooms in) about a point `at` of the way down the drawing, 0 to 1. */
  onZoom?: (factor: number, at: number) => void
  /** Asked to move the view by a fraction of its height; positive moves deeper. */
  onPan?: (fraction: number) => void
}

/** Where the depth axis sits, and where the labels on each side start. */
const axisX = 56
const tickLength = 6

function Shape({ item, layout }: { item: SchematicItem; layout: SchematicLayout }) {
  const { cx, inner, outer, y1, y2 } = item
  const height = y2 - y1
  const dashed = item.assumed ? '3 2' : undefined

  switch (item.kind) {
    case 'formation':
      return <line x1={axisX} x2={layout.centre + layout.maxHalfWidth + 12} y1={y1} y2={y1} stroke="#047857" strokeWidth={0.75} strokeDasharray="6 4" />
    case 'hole':
      return (
        <g stroke="#78716c" strokeWidth={1} strokeDasharray="1 2">
          <line x1={cx - outer} x2={cx - outer} y1={y1} y2={y2} />
          <line x1={cx + outer} x2={cx + outer} y1={y1} y2={y2} />
        </g>
      )
    case 'cement':
      return (
        <g stroke="#94a3b8" strokeWidth={0.5} strokeDasharray={dashed}>
          <rect x={cx - outer} y={y1} width={outer - inner} height={height} fill="url(#schematic-cement)" />
          <rect x={cx + inner} y={y1} width={outer - inner} height={height} fill="url(#schematic-cement)" />
        </g>
      )
    case 'casing':
    case 'tubing': {
      const wall = Math.max(outer - inner, 1.2)
      const fill = item.kind === 'casing' ? '#334155' : '#0369a1'
      return (
        <g fill={fill} stroke="#0f172a" strokeWidth={0.5} strokeDasharray={dashed}>
          <rect x={cx - outer} y={y1} width={wall} height={height} />
          <rect x={cx + outer - wall} y={y1} width={wall} height={height} />
        </g>
      )
    }
    case 'rods':
      return <rect x={cx - outer} y={y1} width={outer * 2} height={height} fill="#64748b" stroke="#334155" strokeWidth={0.5} strokeDasharray={dashed} />
    case 'component':
      return (
        <g strokeDasharray={dashed}>
          <ComponentGlyph symbol={(item.symbol ?? 0) as ComponentSymbol} x={cx - outer} y={y1} width={outer * 2} height={height} />
        </g>
      )
    case 'plug':
      return (
        <g strokeDasharray={dashed}>
          <PlugGlyph symbol={(item.symbol ?? 0) as PlugSymbol} x={cx - outer} y={y1} width={outer * 2} height={height} />
        </g>
      )
    case 'perforation': {
      // A tick through the wall every few units; an open-hole interval is bracketed instead.
      const openHole = item.name.includes('open-hole')
      const count = Math.max(1, Math.round(height / 5))
      const ticks = Array.from({ length: count }, (_, index) => y1 + ((index + 0.5) * height) / count)
      return (
        <g stroke={item.muted ? '#94a3b8' : '#dc2626'} strokeWidth={1.25}>
          {openHole ? (
            <>
              <path d={`M${cx - inner},${y1} L${cx - outer},${y1} L${cx - outer},${y2} L${cx - inner},${y2}`} fill="none" />
              <path d={`M${cx + inner},${y1} L${cx + outer},${y1} L${cx + outer},${y2} L${cx + inner},${y2}`} fill="none" />
            </>
          ) : (
            ticks.map((tick) => (
              <g key={tick}>
                <line x1={cx - outer} x2={cx - inner + 3} y1={tick} y2={tick} />
                <line x1={cx + inner - 3} x2={cx + outer} y1={tick} y2={tick} />
              </g>
            ))
          )}
          {item.muted && !openHole && (
            <>
              <line x1={cx - outer} x2={cx - inner + 3} y1={y1} y2={y2} />
              <line x1={cx + inner - 3} x2={cx + outer} y1={y1} y2={y2} />
            </>
          )}
        </g>
      )
    }
    case 'fluid-level':
      return (
        <g fill="#0ea5e9" stroke="#0284c7" strokeWidth={1.25}>
          <line x1={cx - outer} x2={cx + outer} y1={y1} y2={y1} />
          <path d={`M${cx - 5},${y1 - 7} L${cx + 5},${y1 - 7} L${cx},${y1} Z`} stroke="none" />
        </g>
      )
    case 'depth-mark':
      return <line x1={cx - outer - 8} x2={cx + outer + 8} y1={y1} y2={y1} stroke="#0f172a" strokeWidth={1.25} strokeDasharray={item.recordId.startsWith('td:') ? undefined : '5 3'} />
  }
}

/**
 * Paints a layout. It decides nothing about where things go; that is all in the layout. Every
 * record drawn is a button a keyboard can reach, named with what it is and its depths.
 */
export const SchematicDrawing = forwardRef<SVGSVGElement, Props>(function SchematicDrawing(
  { title, layout, selectedKey, onSelect, onZoom, onPan },
  ref,
) {
  const labelX = layout.centre + layout.maxHalfWidth + 22
  const press = (key: string) => (event: KeyboardEvent) => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault()
      onSelect(key)
    }
  }

  const element = useRef<SVGSVGElement>(null)
  useImperativeHandle(ref, () => element.current!, [])

  // Ctrl and the wheel (or a pinch on a trackpad, which arrives the same way) zoom about the pointer.
  // The plain wheel is left alone so the page still scrolls past a drawing taller than the window.
  // The listener is attached by hand because only then may it stop the browser zooming the page.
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
      const box = svg.getBoundingClientRect()
      const at = box.height > 0 ? Math.min(1, Math.max(0, (event.clientY - box.top) / box.height)) : 0.5
      zoom.current(event.deltaY < 0 ? 0.8 : 1.25, at)
    }
    svg.addEventListener('wheel', wheel, { passive: false })
    return () => svg.removeEventListener('wheel', wheel)
  }, [])

  // Dragging the drawing up or down moves the view; a small movement is a click, not a drag.
  const dragFrom = useRef<number | null>(null)
  const down = (event: PointerEvent<SVGSVGElement>) => {
    dragFrom.current = event.clientY
  }
  function up(event: PointerEvent<SVGSVGElement>) {
    const box = event.currentTarget.getBoundingClientRect()
    const from = dragFrom.current
    dragFrom.current = null
    if (onPan && from !== null && box.height > 0 && Math.abs(event.clientY - from) > 8) {
      onPan((from - event.clientY) / box.height)
    }
  }

  return (
    <svg
      ref={element}
      role="group"
      aria-label={`Schematic of ${title}`}
      viewBox={`0 0 ${layout.width} ${layout.height}`}
      className="schematic h-auto w-full touch-none select-none bg-white"
      fontFamily="ui-sans-serif, system-ui, sans-serif"
      onPointerDown={down}
      onPointerUp={up}
    >
      <SchematicPatterns />

      <g aria-hidden="true" fill="#475569" stroke="#94a3b8" fontSize={11}>
        <line x1={axisX} x2={axisX} y1={layout.ticks[0]?.y ?? 0} y2={layout.ticks.at(-1)?.y ?? 0} strokeWidth={0.75} />
        {layout.ticks.map((tick) => (
          <g key={tick.depth}>
            <line x1={axisX - tickLength} x2={axisX} y1={tick.y} y2={tick.y} strokeWidth={0.75} />
            <text x={axisX - tickLength - 3} y={tick.y + 4} textAnchor="end" stroke="none">
              {num(tick.depth)}
            </text>
          </g>
        ))}
        <line x1={layout.centre} x2={layout.centre} y1={0} y2={layout.height} strokeWidth={0.4} strokeDasharray="2 6" />
      </g>

      {layout.items.map((item) => {
        const selected = item.key === selectedKey
        // A record drawn in several pieces is one button; the other pieces still take a click.
        const first = item.part === 0
        return (
          <g
            key={`${item.key}:${item.part}`}
            role={first ? 'button' : undefined}
            tabIndex={first ? 0 : undefined}
            aria-label={first ? item.name : undefined}
            aria-pressed={first ? selected : undefined}
            aria-hidden={first ? undefined : true}
            data-kind={item.kind}
            data-assumed={item.assumed || undefined}
            data-muted={item.muted || undefined}
            data-warning={item.warning ? true : undefined}
            className="cursor-pointer outline-none focus-visible:opacity-70"
            opacity={item.muted && item.kind !== 'perforation' ? 0.35 : undefined}
            onClick={() => onSelect(item.key)}
            onKeyDown={first ? press(item.key) : undefined}
          >
            <Shape item={item} layout={layout} />
            {selected && (
              <rect
                x={item.cx - item.outer - 4}
                y={item.y1 - 3}
                width={item.outer * 2 + 8}
                height={item.y2 - item.y1 + 6}
                fill="none" stroke="#2563eb"
                strokeWidth={1.5}
                strokeDasharray="4 2"
              />
            )}
            {item.warning && first && (
              <g aria-hidden="true">
                <path
                  d={`M${item.cx + item.outer + 6},${item.y1 + 12} l6,-11 l6,11 Z`}
                  fill="#fcd34d" stroke="#b45309"
                  strokeWidth={0.75}
                />
                <text x={item.cx + item.outer + 12} y={item.y1 + 10.5} textAnchor="middle" fontSize={8} fill="#78350f">
                  !
                </text>
              </g>
            )}
          </g>
        )
      })}

      <g aria-hidden="true" fontSize={11}>
        {layout.labels.map((label) =>
          label.side === 'right' ? (
            <g key={label.itemKey}>
              <path
                d={`M${layout.centre + layout.maxHalfWidth + 2},${label.anchorY} L${labelX - 8},${label.y} L${labelX - 2},${label.y}`}
                fill="none" stroke="#94a3b8"
                strokeWidth={0.5}
              />
              <text x={labelX} y={label.y + 3.5} fill={label.itemKey === selectedKey ? '#1d4ed8' : '#1e293b'} fontWeight={label.itemKey === selectedKey ? 600 : undefined}>
                {label.text}
              </text>
            </g>
          ) : (
            <text key={label.itemKey} x={layout.centre - layout.maxHalfWidth - 6} y={label.y - 3} textAnchor="end" fill="#065f46">
              {label.text}
            </text>
          ),
        )}
      </g>
    </svg>
  )
})
