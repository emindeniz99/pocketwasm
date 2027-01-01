// What a phone needs to put a game on its home screen: one file for each game, which begins with that game, and one for the event demo. Safari on a phone reads none for the games: tools/page/page/games.js.
import samples from '../samples.json'
import { base } from '../../where.mjs'

const icons = ['any', 'maskable'].flatMap(purpose => [192, 512].map(size => ({ src: `${base}look/logo-${size}.png`, sizes: `${size}x${size}`, type: 'image/png', purpose }))), one = (app, name, start_url, scope) => ({ params: { app }, props: { ...name, start_url, scope } })
export const getStaticPaths = () => [one('events/app', samples.name, './index.html', './'), ...Object.entries(samples.games?.names ?? {}).map(([file, name]) => one('game/app/' + file, name, '../index.html?game=' + file, '../'))]
export const GET = ({ props }) => new Response(JSON.stringify({ ...props, display: 'standalone', background_color: '#0d1914', theme_color: '#0d1914', icons }))
