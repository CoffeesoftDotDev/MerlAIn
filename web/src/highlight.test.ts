import { describe, expect, it } from 'vitest'
import { findPassageItems } from './highlight'

describe('findPassageItems', () => {
  it('marks the cited lines only, not other lines sharing their words', () => {
    const lines = [
      'Heroes that travel with their company gain experience.',
      'A journey begins when the company leaves a safe haven, and',
      'the guide chooses the path that they will follow.',
      'Their enemies may follow the company into the wild.',
    ]

    const marked = findPassageItems(lines, 'A journey begins when the company leaves a safe haven, and the guide chooses the path that they will follow.')

    expect(marked).toEqual([false, true, true, false])
  })

  it('matches across hyphenation, ligatures, punctuation and heading markers', () => {
    const lines = ['JOURNEYS', 'The guide must \uFB01nd a safe path for the adven-', 'turers.', '42']

    const marked = findPassageItems(lines, '## Journeys\n\nThe guide must find a safe path for the adventurers')

    expect(marked).toEqual([true, true, true, false])
  })

  it('marks the lines of a short quote that starts and ends mid-line', () => {
    const lines = [
      'When the battle is over, the hero falls',
      'unconscious and must roll to survive the wound.',
      'Another line about heroes and their wounds.',
    ]

    expect(findPassageItems(lines, 'the hero falls unconscious and must')).toEqual([true, true, false])
  })

  it('marks nothing without a passage', () => {
    expect(findPassageItems(['Any line of the page.'], '')).toEqual([false])
  })
})
