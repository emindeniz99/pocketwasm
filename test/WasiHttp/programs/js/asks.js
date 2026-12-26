// Asks the server of Program.cs with fetch. ComponentizeJS makes a component of it, with a JavaScript engine inside, that uses wasi:http 0.2.
export async function check(home, other) {
	const said = [], show = async (what, f) => { try { said.push(`${what}: ${await f()}`); } catch (e) { said.push(`${what}: ${e.name}`); } };
	await show('get', async () => { const r = await fetch(home + '/scores?level=3'); return `${r.status} ${r.headers.get('x-level')} ${await r.text()}`; });
	await show('post', async () => { const r = await fetch(home + '/echo', { method: 'POST', headers: { 'x-key': 'k 1', 'content-type': 'text/plain' }, body: 'Grüße' }); return r.text(); });
	await show('missing', async () => (await fetch(home + '/nothing')).status);
	await show('large', async () => { const b = new Uint8Array(await (await fetch(home + '/large/300000')).arrayBuffer()); return `${b.length} bytes, sum ${b.reduce((x, y) => x + y, 0)}`; });
	await show('too large', async () => (await fetch(home + '/large/2000000')).status);
	await show('another server', async () => (await fetch(other + '/scores')).status);
	await show('at once', async () => { const start = Date.now(), all = await Promise.all([1, 2].map(() => fetch(home + '/slow/300').then(r => r.text()))), took = Date.now() - start; return `${all} ${took >= 290 && took < 550}`; });
	return said.join('\n') + '\n';
}
