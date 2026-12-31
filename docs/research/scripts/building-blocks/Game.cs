// A game with one event, for size.sh beside it: ALL implements each group of version 2. The game itself does next to nothing, so what is measured is the host.
using System;
using System.IO;
using EventSample;
using PocketWasm;
using PocketWasm.Scripts;

sealed class Game : IEventGame
#if ALL
	, IEventViews, IEventHappenings, IEventFacts, IEventScreens, IEventStatistics
#endif
{
	static int said;
	static void Say(object what) { said += what == null ? 0 : 1; Console.WriteLine(said); }
	public string PlayerName { get { return "a"; } }
	public int Level { get { return said; } }
	public int Coins { get { return said; } }
	public string[] Bought { get { return new string[said]; } }
	public string NameOf(Item[] items) { return items.Length + ""; }
	public void Pay(int price) { Say(price); }
	public void AskToPay(int price, Action<bool> answer) { answer(said > 4); }
	public void Give(string giving, Item[] items) { Say(giving); }
	public void Sold(string offer) { Say(offer); }
	public void ShowOffer(string eventName, Offer offer, double secondsLeft) { Say(offer); }
	public void HideOffer(string eventName, string id) { Say(id); }
	public void ShowBadge(string eventName, string text, double secondsLeft) { Say(text); }
	public void HideBadge(string eventName) { Say(null); }
	public void ShowWindow(string eventName, WindowContent content, Action<int> answer) { answer(said); }
	public string Load(string key) { return said > 5 ? key : null; }
	public void Save(string key, string text) { Say(text); }
	public string Setting(string name) { return name; }
	public void Request(string path, string body, int most, Action<int, string> answer) { answer(most, body); }
	public void LoadPicture(string name, Action<bool> answer) { answer(said > 3); }
	public void DropPicture(string name) { Say(name); }
	public void PlaySound(string name) { Say(name); }
	public void PlayEffect(string name) { Say(name); }
	public void FindProducts(string[] ids, Action<Product[]> answer) { answer(new Product[said]); }
	public void Buy(string id, Action<string> answer) { answer(id); }
	// JsonUtility of a game has these; it is in Unity and not in what an event adds.
	public T Read<T>(string json) { return Activator.CreateInstance<T>(); }
	public string Write<T>(T value) { Say(value); return "{\"list\":[]}"; }
#if ALL
	public void ShowView(string eventName, Part view, Action<string, string> used) { Say(view); used("a", "b"); }
	public string[] Happenings { get { return new[] { "levelWon" }; } }
	public Facts Facts { get { return new Facts(); } }
	public string Player { get { return null; } }
	public string Secret { get { return null; } }
	public bool OpenScreen(string name, string data) { Say(name); return true; }
	public void Track(string eventName, int version, string name, Fact[] facts) { Say(facts); }
#endif

	static void Main(string[] a)
	{
		if (a.Length == 0) return;
		var host = new EventHost("a", new Game());
		var script = new JzScript(new Module(File.ReadAllBytes(a[0])), host.Functions);
		host.Begin(script);
		script.Call("start");
		host.Advance(16);
#if ALL
		host.Tell("levelWon", 1);
#endif
		host.End();
	}
}
