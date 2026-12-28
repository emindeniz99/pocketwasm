---@meta
---@diagnostic disable: duplicate-doc-field, duplicate-set-field, duplicate-doc-alias
-- Made from Kinds in C#. Change it there.

---How rare a thing is.
---@alias Rarity "common" | "rare" | "veryRare"

---@alias Side "left" | "right" | "middle"

---@class Point
---@field x number
---@field y number

---@class Price
---@field gold number

---A thing with everything in it.
---@class Thing
---@field tiny integer
---@field name string What players read.
---@field large integer
---@field rarity Rarity
---@field at? Point
---@field note? string
---@field path Point[]
---@field isOpen boolean

---Somebody of the game.
---@class Hero
---@field name string
---@field hp integer
local Hero = {}

---Takes some points.
---@param damage integer
---@return integer
function Hero:hit(damage) end

---@param other Hero
---@return Hero
function Hero:friend(other) end

---@class Item
---@field name string
local Item = {}

---Gives back what it gets.
---@class kindslib
---@field gold number
---@field count integer
---@field best Rarity
---@field sword Item
kinds = {}

---@param n integer
---@param x string[]
---@return string
function kinds.back2(n, x) end

---@param x boolean
---@return boolean
function kinds.bool(x) end

---@param x integer
---@return integer
function kinds.u8(x) end

---@param x integer
---@return integer
function kinds.s8(x) end

---@param x integer
---@return integer
function kinds.u16(x) end

---@param x integer
---@return integer
function kinds.s16(x) end

---@param x integer
---@return integer
function kinds.u32(x) end

---@param x integer
---@return integer
function kinds.s32(x) end

---@param x integer
---@return integer
function kinds.u64(x) end

---@param x integer
---@return integer
function kinds.s64(x) end

---@param x number
---@return number
function kinds.f32(x) end

---@param x number
---@return number
function kinds.f64(x) end

---@param x string
---@return string
function kinds.text(x) end

---@param x string
---@return string
function kinds.bytes(x) end

---@param x Rarity
---@return Rarity
function kinds.rarity(x) end

---@param x Side
---@return Side
function kinds.side(x) end

---@param x? integer
---@return integer?
function kinds.maybe(x) end

---@param x? string
---@return string?
function kinds.maybeText(x) end

---@param x Point
---@return Point
function kinds.point(x) end

---@param x Price
---@return Price
function kinds.price(x) end

---@param x Thing
---@return Thing
function kinds.thing(x) end

---@param x? Thing
---@return Thing?
function kinds.maybeThing(x) end

---@param x Thing[]
---@return Thing[]
function kinds.things(x) end

---@param x string[]
---@return string[]
function kinds.texts(x) end

---@param x integer[][]
---@return integer[][]
function kinds.lists(x) end

---@param x (string?)[]
---@return (string?)[]
function kinds.holes(x) end

---@param x Rarity[]
---@return Rarity[]
function kinds.rarities(x) end

---@param x Side[]
---@return Side[]
function kinds.sides(x) end

---@param text string
function kinds.say(text) end

---@param a string
---@param b integer
---@param c Thing
---@param d boolean
---@param e string?
---@param f number
---@return string
function kinds.many(a, b, c, d, e, f) end

---@param a string
---@param b string
---@param c string
---@param d string
---@param e string
---@param f string
---@param g string
---@param h string
---@return string
function kinds.sixteen(a, b, c, d, e, f, g, h) end

---@param a string
---@param b string
---@param c string
---@param d string
---@param e string
---@param f string
---@param g string
---@param h string
---@param i boolean
---@return string
function kinds.seventeen(a, b, c, d, e, f, g, h, i) end

---@param x Side
---@return string
function kinds.sided(x) end

---@param count integer
---@return string
function kinds.letters(count) end

---Raises an error with the reason when it does not work.
---@param price number
---@return number
function kinds.pay(price) end

---Raises an error with the reason when it does not work.
---@param good boolean
function kinds.check(good) end

---@return integer
function kinds.broken() end

---@return string
function kinds.nothing() end

---@param name string
---@return Hero?
function kinds.find(name) end

---@param name string
---@return Hero
function kinds.make(name) end

---@return Hero[]
function kinds.all() end

---@param item Item
---@return string
function kinds.use(item) end

---@param team Hero[]
---@param last? Hero
---@return integer
function kinds.strength(team, last) end

---@async
---@param text string
---@param buttons string[]
---@return integer?
function kinds.ask(text, buttons) end

---@async
---@param name string
---@return string
function kinds.load(name) end

---Raises an error with the reason when it does not work.
---@async
---@param name string
---@return string
function kinds.get(name) end

---@async
---@param x integer
---@return integer
function kinds.soon(x) end

---@async
function kinds.later() end

---@param a string
---@param b? integer
---@param c? string
---@param d? Rarity
---@param e? number
---@return string
function kinds.optional(a, b, c, d, e) end

---Whatever a script has. Compiled guests do not see it.
---@param x? any
---@return any?
function kinds.any(x) end

---@param first string
---@param ... any
---@return any[]
function kinds.rest(first, ...) end

---A list, for once not of all arguments.
---@param list any[]
---@param other? any
---@return integer
function kinds.size(list, other) end
