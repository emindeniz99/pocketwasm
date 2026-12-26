declare module "game" {
  export interface Deep { inner: Deep[] }
  export function number(x: number): number
  export function text(x: string): string
  export function list(x: string[]): string[]
  export function again(n: number): number
  export function later(name: string): Promise<number>
  export function askThen(run: (value: number) => void): void
  export function answer(run: (value: number) => void): void
}
