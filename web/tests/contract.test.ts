// @vitest-environment node
// Kept outside web/src: the Docker image builds from web/ only, without the contract.
import { readdirSync, readFileSync } from 'node:fs'
import { expect, test } from 'vitest'

const source = new URL('../src/', import.meta.url)
const contract = new URL('../../contracts/openapi/merlain-api-v1.json', import.meta.url)

const anyParameter = (path: string) => path.replace(/\$\{[^}]*\}|\{[^}]*\}/g, '{}').split('?')[0]

test('the UI only calls routes described by the API contract', () => {
  const described = new Set(Object.keys(JSON.parse(readFileSync(contract, 'utf8')).paths).map(anyParameter))
  const called = readdirSync(source, { recursive: true, encoding: 'utf8' })
    .filter((file) => /\.tsx?$/.test(file) && !file.includes('.test.'))
    .flatMap((file) => [...readFileSync(new URL(file.replaceAll('\\', '/'), source), 'utf8')
      .matchAll(/(['"`])(\/api\/.*?)\1/g)].map((match) => anyParameter(match[2])))

  expect(called).toContain('/api/v1/threads/{}/messages')
  expect(called.filter((path) => !described.has(path))).toEqual([])
})
