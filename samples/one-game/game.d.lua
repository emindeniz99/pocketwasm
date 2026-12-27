---@meta
---@diagnostic disable: duplicate-doc-field, duplicate-set-field, duplicate-doc-alias
-- Made from Game in C#. Change it there.

---@alias Rarity "common" | "rare" | "epic"

---Something that the shop sells. A struct is copied.
---@class Offer
---@field name string
---@field price integer
---@field rarity Rarity

---A hero of the player. The object stays in C#, and guests hold a number for it.
---@class Hero
---@field name string
---@field hp integer
local Hero = {}

---Drinks a potion.
---@param points integer
---@return integer
function Hero:heal(points) end

---The game, as guests see it.
---@class gamelib
---@field gold integer What the player owns.
game = {}

---A line in the log of the game.
---@param text string
function game.log(text) end

---Takes gold for something.
---Raises an error with the reason when it does not work.
---@param price integer
function game.pay(price) end

---What the shop has today.
---@return Offer[]
function game.offers() end

---The hero with this name, or nothing.
---@param name string
---@return Hero?
function game.find(name) end

---Asks the player. Gives the number of the button from 0 on, or nothing when the window was closed.
---@async
---@param text string
---@param buttons string[]
---@return integer?
function game.ask(text, buttons) end
