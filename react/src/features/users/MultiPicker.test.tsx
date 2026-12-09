import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { describe, expect, it } from 'vitest'
import { MultiPicker } from './MultiPicker'

const options = [
  { id: 'r1', name: 'North Loop' },
  { id: 'r2', name: 'South Loop' },
  { id: 'r3', name: 'River Road' },
]

function Harness({ initial = [] as string[] }) {
  const [value, setValue] = useState(initial)
  return (
    <>
      <MultiPicker label="Routes" addLabel="Add a route" options={options} value={value} onChange={setValue} />
      <output>{value.join(',')}</output>
    </>
  )
}

describe('MultiPicker', () => {
  it('filters as you type and adds the highlighted option with Enter', async () => {
    render(<Harness />)
    const input = screen.getByRole('combobox', { name: 'Routes' })
    await userEvent.type(input, 'loop')
    expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['North Loop', 'South Loop'])
    await userEvent.keyboard('{ArrowDown}{Enter}')
    expect(screen.getByRole('status')).toHaveTextContent('r2')
    expect(input).toHaveValue('')
    // What is already chosen is not offered again.
    await userEvent.type(input, 'loop')
    expect(screen.getAllByRole('option').map((x) => x.textContent)).toEqual(['North Loop'])
  })

  it('adds an option by clicking it and shows what is chosen as removable chips', async () => {
    render(<Harness initial={['r3']} />)
    const chosen = screen.getByRole('list', { name: 'Routes chosen' })
    expect(within(chosen).getAllByRole('listitem').map((x) => x.textContent)).toEqual(['River Road'])
    await userEvent.click(screen.getByRole('combobox', { name: 'Routes' }))
    await userEvent.click(screen.getByRole('option', { name: 'North Loop' }))
    expect(screen.getByRole('status')).toHaveTextContent('r3,r1')
    await userEvent.click(screen.getByRole('button', { name: 'Remove River Road' }))
    expect(screen.getByRole('status')).toHaveTextContent(/^r1$/)
  })

  it('removes the last chip with Backspace in an empty box, and closes the list with Escape', async () => {
    render(<Harness initial={['r1', 'r2']} />)
    const input = screen.getByRole('combobox', { name: 'Routes' })
    await userEvent.click(input)
    expect(input).toHaveAttribute('aria-expanded', 'true')
    await userEvent.keyboard('{Escape}')
    expect(input).toHaveAttribute('aria-expanded', 'false')
    await userEvent.keyboard('{Backspace}')
    expect(screen.getByRole('status')).toHaveTextContent(/^r1$/)
  })

  it('says when nothing matches', async () => {
    render(<Harness />)
    await userEvent.type(screen.getByRole('combobox', { name: 'Routes' }), 'zzz')
    expect(screen.getByText('Nothing matches.')).toBeInTheDocument()
    expect(screen.queryByRole('option')).not.toBeInTheDocument()
  })

  it('still shows a chosen id whose name is not among the options', () => {
    render(<Harness initial={['gone']} />)
    expect(within(screen.getByRole('list', { name: 'Routes chosen' })).getByText('(no longer exists)')).toBeInTheDocument()
  })
})
