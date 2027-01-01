// Where the site stands: BASE=/pocketwasm/next builds it for a trial beside the one that is online, and search engines are asked to leave a trial alone.
export const origin = 'https://emindeniz99.github.io', home = '/pocketwasm/'
export const base = `/${(process.env.BASE ?? home).replace(/^\/|\/$/g, '')}/`.replace('//', '/')
export const address = origin + base, isTrial = base !== home
/** The address of a part of the site by the name that src/head.mjs and src/band.mjs have for it. */
export const to = part => ({ '': base, licence: 'https://github.com/emindeniz99/pocketwasm/blob/main/LICENSE', licences: base + 'licences.txt' })[part] ?? `${base}${part}/`
