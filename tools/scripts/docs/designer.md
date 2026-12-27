# Events for designers

You need no code. The names of the buttons here are the English ones; at the top right the panel speaks other languages too: in Turkish **Begin with** is *Şablon*, **Start** *Başlat*, **New player** *Yeni oyuncu*, **Check** *Denetle*, **Save** *Kaydet*.

A template is an event that somebody has written and tested; you fill in what it says and gives.

The whole way in seven pictures: [English](pictures/panel-en.gif), [Turkish](pictures/panel-tr.gif).

You need the address of the panel, which a programmer of your team [starts once](../README.md#the-panel).

1. Open the panel and wait until **Ready** stands at the top. The first time that takes 5 to 15 seconds. Then choose under **Begin with**: an offer, seven days of rewards, a wheel of fortune, a questionnaire, a treasure hunt, a level race, a balloon, a treasure, a message or a countdown. [Five of them in pictures](five-events.md).
2. Fill in the form. What cannot be stands in red below its field, also more than the game gives at a time.
   The language is at the top right.
3. Press **Start** and play it as a player would. **+1 h** and **+1 day** let time pass. Press **Start** again after a day, as a player who comes back; **New player** begins today, with an empty bag.
   What goes wrong stands in red below the phone.
4. Try a player who should not get it: change the level or the coins, then **New player**.
5. Press **Check**, choose a name, a version and when it begins and ends, then **Save**. After any change, check again: only what was checked can be saved.
6. Give `NAME.VERSION.wasm` and `NAME.json` to the person who puts them where the game looks, and keep the third file, the source. To change the event later, choose that file under **Open a saved event**.

All times are UTC; below them stands the time where you are. A preview is no phone: look at long texts once in the real game.

You miss a kind of event? A programmer adds one with three files in `templates/`: the script, its tests, and the form.
