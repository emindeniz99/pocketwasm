// An event that writes lines without end, in its start and in a timer.
export function start(settings: string): boolean { setInterval(() => { for (let i = 0; i < 5000; i++) console.log("line " + i) }, 1); return true }
export function touched(): void {}
