---@meta
---@diagnostic disable: duplicate-doc-field, duplicate-set-field, duplicate-doc-alias
-- Made from Game in C#. Change it there.

---How rare a thing is.
---"legendary": since app 2.1. An older one takes it for an error.
---@alias Rarity "common" | "rare" | "legendary"

---@class Hero
---@field hp integer
---Up, for a while.
---Not every app has it. Ask first: if hero.fly then
---Since app 2.1.
---@field fly? fun(self: Hero, height: number): boolean
local Hero = {}

---@param by integer
---@return integer
function Hero:hit(by) end

---@class Offer
---@field name string
---@field left? string Not every app has it. Since app 2.1.

---What scripts can do.
---@class gamelib
---@field gold integer
---@field best Rarity
---@field bonus? string Not every app has it. Ask first: if game.bonus then Since app 2.1.
---Not every app has it. Ask first: if game.hero then
---Since app 2.0.
---@field hero? fun(): Hero
---Not every app has it. Ask first: if game.offers then
---Since app 2.0.
---@field offers? fun(): Offer[]
---Gives gold.
---Not every app has it. Ask first: if game.gift then
---Since app 2.1.
---@field gift? (fun(count: integer, why?: string))
---Not every app has it. Ask first: if game.ask then
---Since app 3.0.
---@field ask? async fun(text: string): integer?
---Only for a while.
---Not every app has it. Ask first: if game.old then
---Since app 2.0.
---The last app that has it is 2.1.
---@field old? (fun(count: integer))
game = {}

---@param price integer
function game.pay(price) end
