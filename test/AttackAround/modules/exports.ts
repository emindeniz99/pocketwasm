// A script whose own function has the name that the glue uses for answers and timers.
let got = ""
export function run(): void { setTimeout(() => { got += "t" }, 5) }
export function answer(x: number): number { return x * 2 }
export function seen(): string { return got }
