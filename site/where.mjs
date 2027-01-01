// Where the site stands: BASE=/pocketwasm/next builds it for a trial beside the one that is online, and search engines are asked to leave a trial alone.
export const origin = 'https://emindeniz99.github.io', home = '/pocketwasm/'
export const base = `/${(process.env.BASE ?? home).replace(/^\/|\/$/g, '')}/`.replace('//', '/')
export const address = origin + base, isTrial = base !== home
