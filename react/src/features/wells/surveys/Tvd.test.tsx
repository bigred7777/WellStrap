import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { TvdCell, tvdText } from './Tvd'

describe('tvdText', () => {
  it('gives a depth to the foot, and an interval as two', () => {
    expect(tvdText(7972.96, null)).toBe('7,973')
    expect(tvdText(8360.6, 8362.4)).toBe('8,361 to 8,362')
    expect(tvdText(8361.2, 8361.4)).toBe('8,361')
    expect(tvdText(null, null)).toBe('')
  })
})

describe('TvdCell', () => {
  it('marks a projected depth', () => {
    render(
      <table>
        <tbody>
          <tr>
            <TvdCell top={7972.96} bottom={7973.1} projected />
          </tr>
        </tbody>
      </table>,
    )
    expect(screen.getByRole('cell')).toHaveTextContent('7,973 projected')
    expect(screen.getByText('projected')).toHaveAttribute('title', 'Below the last survey station: projected along its direction.')
  })
})
