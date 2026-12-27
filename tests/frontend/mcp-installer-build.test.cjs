const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const os = require('node:os')
const path = require('node:path')
const { createRequire } = require('node:module')
const { pathToFileURL } = require('node:url')

const frontend = path.resolve(__dirname, '../../src/user_portal/frontend')
const portal = createRequire(path.join(frontend, 'package.json'))

test('Vite delivers the reviewed LF installer and rejects other byte changes', async t => {
  const { build, loadConfigFromFile } = await import(pathToFileURL(portal.resolve('vite')))
  const { config } = await loadConfigFromFile(
    { command: 'build', mode: 'production' }, path.join(frontend, 'vite.config.ts'), frontend,
  )
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'portal-installer-'))
  t.after(() => fs.rmSync(root, { recursive: true, force: true }))
  fs.writeFileSync(path.join(root, 'index.html'), '<title>Installer test</title>')
  const mcp = path.join(root, 'public/mcp')
  fs.mkdirSync(mcp, { recursive: true })
  const source = path.join(frontend, 'public/mcp')
  fs.copyFileSync(path.join(source, 'setup.html'), path.join(mcp, 'setup.html'))
  const lf = fs.readFileSync(path.join(source, 'install.py'), 'utf8').replace(/\r\n/g, '\n')
  const installer = path.join(mcp, 'install.py')
  const run = () => build({ root, configFile: false, plugins: config.plugins, logLevel: 'silent' })

  for (const input of [lf, lf.replace(/\n/g, '\r\n')]) {
    fs.writeFileSync(installer, input)
    await run()
    assert.equal(fs.readFileSync(path.join(root, 'dist/mcp/install.py'), 'utf8'), lf)
    assert.equal(fs.readFileSync(installer, 'utf8'), input)
  }
  fs.appendFileSync(installer, '# unreviewed change\n')
  await assert.rejects(run, /MCP installer SHA-256 mismatch/)
})
