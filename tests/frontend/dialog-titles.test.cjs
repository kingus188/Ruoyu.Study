const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const { test } = require('node:test')
const { createRequire } = require('node:module')

const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/user_portal/frontend/package.json'))
const { parse } = portal('@vue/compiler-sfc')

test('headings in native dialog headers use the shared dialog title style', () => {
  const missing = []
  function inspect(node, file, parentTag, inHeader = false) {
    if (node.tag === 'header') inHeader = parentTag === 'dialog'
    if (inHeader && /^h[1-6]$/.test(node.tag)) {
      const classes = node.props.find(prop => prop.name === 'class')?.value?.content.split(/\s+/)
      if (!classes?.includes('dialog-title')) missing.push(`${file}:${node.loc.start.line}`)
    }
    for (const child of node.children ?? []) {
      if (child.tag) inspect(child, file, node.tag === 'template' ? parentTag : node.tag, inHeader)
    }
  }
  for (const dir of ['ruoyu.common/frontend/shared', 'user_portal/frontend/src', 'teacher_portal/frontend/src']) {
    const base = path.join(root, 'src', dir)
    for (const file of fs.readdirSync(base, { recursive: true }).filter(f => f.endsWith('.vue'))) {
      const source = fs.readFileSync(path.join(base, file), 'utf8')
      if (!source.includes('<dialog')) continue
      const { descriptor } = parse(source, { filename: file })
      inspect(descriptor.template.ast, path.join(dir, file))
    }
  }
  assert.deepEqual(missing, [], 'Add dialog-title to the window heading at ' + missing.join(', '))
})
