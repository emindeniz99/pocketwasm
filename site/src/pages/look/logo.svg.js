import { logoFile } from '../../art.mjs'
export const GET = () => new Response(logoFile, { headers: { 'content-type': 'image/svg+xml' } })
