declare module "game" {
  export interface Thing { name: string; list: number[]; inner: { on: boolean | null } }
  export function number(x: number): number
  export function text(x: string): string
  export function truth(x: boolean): boolean
  export function maybe(x: string | null): string | null
  export function maybeNumber(x?: number): number | null
  export function bytes(x: Uint8Array): Uint8Array
  export function thing(x: Thing): Thing
  export function list(x: string[]): string[]
  export function later(text: string, answer: (thing: Thing | null) => void): void
  export function nothing(): void
  export function now(text: string): string
}
