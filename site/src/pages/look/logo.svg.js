import { logo } from '../../art.mjs'
export const GET = () => new Response(logo(64), { headers: { 'content-type': 'image/svg+xml' } })
