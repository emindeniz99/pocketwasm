interface Hero { name: string; hit?(points: number): void }
const heroes: Map<string, Hero> = new Map([['Ada', { name: 'Ada' } as Hero]])
function hit(who: string, points: number = 3): void {
	const hero: Hero = heroes.get(who)!; (hero as Required<Hero>).hit(points)
}
