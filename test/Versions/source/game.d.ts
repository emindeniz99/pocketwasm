declare module "game" {
  export function say(text: string, count: number, yes: boolean): string
  export function bytes(all: Uint8Array): number
  export function part(text: string, short: string): number
  export function ask(text: string): Promise<string>
}
