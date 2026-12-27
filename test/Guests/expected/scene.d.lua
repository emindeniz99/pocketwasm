---@meta
---@diagnostic disable: duplicate-doc-field, duplicate-set-field, duplicate-doc-alias
-- Made from Scene in C#. Change it there.

---@class Foe
---@field hp integer
local Foe = {}

---@param by integer
---@return integer
function Foe:hit(by) end

---Raises an error with the reason when it does not work.
---@return integer
function Foe:bite() end

---@class Blow
---@field who Foe
---@field points integer

---@class scenelib
---@field nearest Foe
scene = {}

---@return Foe
function scene.find() end

---@return Foe?
function scene.seek() end

---@return Foe[]
function scene.all() end

---@return Blow
function scene.last() end

---@async
---@return Foe
function scene.wait() end

---@param foe Foe
function scene.take(foe) end
