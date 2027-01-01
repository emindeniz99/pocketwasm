import { defineConfig, passthroughImageService } from 'astro/config'
import starlight from '@astrojs/starlight'
import { groups } from './guides.mjs'
import { base, isTrial, origin } from './where.mjs'

const meta = (name, content, attribute = 'property') => ({ tag: 'meta', attrs: { [attribute]: name, content } })
export default defineConfig({
  site: origin, base, trailingSlash: 'always', outDir: process.env.OUT ?? 'dist',
  // The policy of the front page allows no script in its text but one that it names.
  vite: { build: { assetsInlineLimit: 0 }, server: { fs: { allow: ['..'] } } },
  // The pictures have their size already.
  image: { service: passthroughImageService() },
  integrations: [starlight({
    title: 'PocketWasm', favicon: '/look/logo.svg', components: { SiteTitle: './src/docs/SiteTitle.astro', Footer: './src/docs/Footer.astro' }, customCss: ['./src/docs/docs.css'],
    social: [{ icon: 'github', label: 'GitHub', href: 'https://github.com/emindeniz99/pocketwasm' }],
    sidebar: [{ label: 'All guides', slug: 'docs' }, ...groups.map(({ label, guides }, i) => ({ label, collapsed: i > 3 && label !== 'For AI agents', items: guides.map(({ slug, title }) => ({ label: title, slug: `docs/${slug}` })) }))],
    head: [
      { tag: 'link', attrs: { rel: 'stylesheet', href: base + 'look/look.css' } }, { tag: 'link', attrs: { rel: 'preload', as: 'font', type: 'font/woff2', crossorigin: true, href: base + 'look/fonts/inter.woff2' } },
      meta('og:image', `${origin}${base}pictures/share.png`), ...isTrial ? [meta('robots', 'noindex', 'name')] : [],
    ],
    // Coloured while the site is built: no page carries a program for it.
    expressiveCode: { themes: ['github-dark-default', 'github-light-default'], useStarlightUiThemeColors: true, styleOverrides: { codeBackground: 'var(--look-paper)', borderColor: 'var(--look-line)', borderRadius: '14px', codeFontFamily: 'var(--look-code)', uiFontFamily: 'var(--look-words)', codeFontSize: '.875rem', frames: { shadowColor: 'transparent', editorBackground: 'var(--look-paper)', terminalBackground: 'var(--look-paper)', terminalTitlebarBackground: 'var(--look-paper)', editorTabBarBackground: 'var(--look-soft)', editorActiveTabBackground: 'var(--look-paper)', editorActiveTabIndicatorTopColor: 'var(--look-leaf)' } } },
  })],
})
