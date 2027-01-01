// What a phone needs to put a game on its home screen: one file for each game, which begins with that game, and one for the event demo.
import samples from '../samples.json'
import { base } from '../../where.mjs'

const icons = ['any', 'maskable'].flatMap(purpose => [192, 512].map(size => ({ src: `${base}look/logo-${size}.png`, sizes: `${size}x${size}`, type: 'image/png', purpose }))), one = (app, name, start_url, scope) => ({ params: { app }, props: { name: `${name}, a game of PocketWasm`, short_name: name, start_url, scope } })
export const getStaticPaths = () => [one('events/app', 'Garden', './index.html', './'), ...Object.keys(samples.games?.texts ?? {}).map(file => { const [name, kind] = file.split('.'); return one('game/app/' + file, name[0].toUpperCase() + name.slice(1) + (kind === 'ts' ? ' in TypeScript' : ''), '../index.html?game=' + file, '../') })]
export const GET = ({ props }) => new Response(JSON.stringify({ ...props, display: 'standalone', background_color: '#0d1914', theme_color: '#0d1914', icons }))
