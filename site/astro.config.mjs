import { defineConfig, passthroughImageService } from 'astro/config'
import starlight from '@astrojs/starlight'
import { groups } from './guides.mjs'
import { base, isTrial, origin } from './where.mjs'

/** The colours of code in a guide: those of the look, as numbers, for Expressive Code measures whether they are strong enough. */
const code = (type, back, ink, note, word, text, number) => ({ name: 'pocket-' + type, type, colors: { 'editor.background': back, 'editor.foreground': ink }, tokenColors: [
  { scope: ['comment', 'punctuation.definition.comment'], settings: { foreground: note } }, { scope: ['string', 'punctuation.definition.string', 'markup.inline.raw'], settings: { foreground: text } }, { scope: ['constant.numeric', 'constant.language', 'constant.character'], settings: { foreground: number } },
  { scope: ['keyword', 'storage', 'entity.name.tag', 'variable.language', 'support.type.property-name'], settings: { foreground: word } }, { scope: ['keyword.operator'], settings: { foreground: ink } }] })

const meta = (name, content, attribute = 'property') => ({ tag: 'meta', attrs: { [attribute]: name, content } })
export default defineConfig({
  site: origin, base, trailingSlash: 'always', outDir: process.env.OUT ?? 'dist',
  // The policy of the front page allows no script in its text but one that it names.
  vite: { build: { assetsInlineLimit: 0 }, server: { fs: { allow: ['..'] } } },
  // The pictures have their size already.
  image: { service: passthroughImageService() },
  integrations: [starlight({
    title: 'PocketWasm', favicon: '/look/logo.svg', components: { PageFrame: './src/docs/PageFrame.astro', TwoColumnContent: './src/docs/Columns.astro', PageSidebar: '@astrojs/starlight/components/TableOfContents.astro', ThemeProvider: './src/docs/Theme.astro', Footer: './src/docs/Footer.astro', ...Object.fromEntries(['Header', 'SkipLink', 'PageTitle', 'MobileMenuFooter'].map(name => [name, './src/docs/None.astro'])) }, disable404Route: true, customCss: ['./src/docs/docs.css'],
    sidebar: [{ label: 'All guides', slug: 'docs' }, ...groups.map(({ label, guides }, i) => ({ label, collapsed: i > 3 && label !== 'For AI agents', items: guides.map(({ slug, title }) => ({ label: title, slug: `docs/${slug}` })) }))],
    head: [
      meta('viewport', 'width=device-width, initial-scale=1, viewport-fit=cover', 'name'), { tag: 'meta', attrs: { name: 'theme-color', content: '#bfe3ff' } },
      { tag: 'link', attrs: { rel: 'apple-touch-icon', href: base + 'look/logo-180.png' } }, { tag: 'link', attrs: { rel: 'stylesheet', href: base + 'look/look.css' } }, { tag: 'link', attrs: { rel: 'stylesheet', href: base + 'look/head.css' } }, { tag: 'link', attrs: { rel: 'preload', as: 'font', type: 'font/woff2', crossorigin: true, href: base + 'look/fonts/rubik.woff2' } },
      meta('og:image', `${origin}${base}pictures/share.png`), ...isTrial ? [meta('robots', 'noindex', 'name')] : [],
    ],
    // Coloured while the site is built: no page carries a program for it.
    expressiveCode: { themes: [code('dark', '#08110d', '#eef6ef', '#9fb5a8', '#c9c0ff', '#a9e5a8', '#ffc49a'), code('light', '#eef5f0', '#12261e', '#44564c', '#3a2fc4', '#0f6535', '#9a3d0a')], useStarlightUiThemeColors: true, styleOverrides: { codeBackground: 'var(--look-paper)', borderColor: 'var(--look-line)', borderRadius: '16px', codeFontFamily: 'var(--look-code)', uiFontFamily: 'var(--look-words)', codeFontSize: '.875rem', frames: { shadowColor: 'transparent', editorBackground: 'var(--look-paper)', terminalBackground: 'var(--look-paper)', terminalTitlebarBackground: 'var(--look-paper)', editorTabBarBackground: 'var(--look-soft)', editorActiveTabBackground: 'var(--look-paper)', editorActiveTabIndicatorTopColor: 'var(--look-leaf)' } } },
  })],
})
