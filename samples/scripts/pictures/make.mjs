// make.mjs: draws each NAME.svg of this folder as NAME.png, 512 dots wide, for Assets/Resources/events and for the panel. Needs Playwright.
import fs from 'node:fs'
import { createRequire } from 'node:module'
import { fileURLToPath } from 'node:url'
const { chromium } = createRequire(import.meta.url)('playwright'), at = (f) => fileURLToPath(new URL(f, import.meta.url))
const browser = await chromium.launch(), page = await browser.newPage({ viewport: { width: 512, height: 512 } })
for (const f of fs.readdirSync(at('.')).filter(f => f.endsWith('.svg'))) {
  await page.setContent(`<body style="margin:0">${fs.readFileSync(at(f), 'utf8')}`)
  await page.screenshot({ path: at(f.replace('.svg', '.png')), omitBackground: true })
}
await browser.close()
