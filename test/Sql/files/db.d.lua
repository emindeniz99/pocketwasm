---@meta
---@diagnostic disable: duplicate-doc-field, duplicate-set-field, duplicate-doc-alias
-- Made from Sql in C#. Change it there.

---Values of all kinds that SQLite has, for compiled plugins, which want types: a letter for each in Kinds, and the value in the list for that letter. n: null, w: Wholes, f: Numbers, t: Texts, b: Bytes.
---@class SqlValues
---@field kinds string
---@field wholes integer[]
---@field numbers number[]
---@field texts string[]
---@field bytes string[]

---@class SqlRows
---@field columns string[] Empty when there is no row.
---@field values SqlValues Row after row.

---The game's database for plugins and scripts, as "db". They read all of it, and write nothing until you raise MostChanges. Copy this file and change it; it needs no tick but the one for classes with [Guest]. docs/sql.md
---@class dblib
---@field version integer Such as 3019003 for 3.19.3. A script asks it before it uses what came later, such as window functions, 3025000.
db = {}

---One statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks. A script gets a list of objects, one for each row, with the names of the columns.
---@param sql string
---@param ... any
---@return any[]
function db.rows(sql, ...) end

---For compiled plugins: one statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks.
---Raises an error with the reason when it does not work.
---@param sql string
---@param values SqlValues
---@return SqlRows
function db.table(sql, values) end

---One INSERT, UPDATE, DELETE or REPLACE, whole or not at all, and a value for each of its question marks. Tables, indexes and transactions belong to the game. Gives how many rows it changed.
---@param sql string
---@param ... any
---@return integer
function db.execute(sql, ...) end

---For compiled plugins: one INSERT, UPDATE, DELETE or REPLACE, whole or not at all. Gives how many rows it changed.
---Raises an error with the reason when it does not work.
---@param sql string
---@param values SqlValues
---@return integer
function db.change(sql, values) end
