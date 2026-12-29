-- Runs the calculations of Path of Building for PoE 2 without its window, and answers questions about the character.
-- Sidekick starts it with LuaJIT in the folder of Path of Building's own files, none of which are changed. Every line it reads
-- is a question as JSON, and it writes one line with the answer for each. See DamageEngine.cs for the other side.

local protocol = io.stdout

-- Everything else Path of Building prints goes to the error output, so it never gets between the answers.
function print(...)
	local parts = { }
	for i = 1, select("#", ...) do
		parts[i] = tostring((select(i, ...)))
	end
	io.stderr:write(table.concat(parts, "\t"), "\n")
end

-- The real library is only needed to edit text with other alphabets.
package.preload["lua-utf8"] = function()
	return setmetatable({
		next = function(text, index, count)
			index = (index or 1) + (count or 1)
			return index >= 1 and index <= #text + 1 and index or nil
		end,
	}, { __index = string })
end

-- Nothing here may use the network.
local require_ = require
function require(name)
	if name == "lcurl.safe" then
		return nil
	end
	return require_(name)
end

arg = { }
dofile("_SimpleGraphic.def.lua")

local started = os.clock()
function GetTime()
	return math.floor((os.clock() - started) * 1000)
end

local callbacks = { }
__callbackTable__ = callbacks
function runCallback(name, ...)
	if callbacks[name] then
		return callbacks[name](...)
	elseif __mainObject__ and __mainObject__[name] then
		return __mainObject__[name](__mainObject__, ...)
	end
end

dofile("Launch.lua")
local launcher = __mainObject__

-- Sidekick brings the version it was tested with.
function launcher:CheckForUpdate()
end

local function getError()
	local message = launcher.promptMsg
	launcher.promptMsg = nil
	if not message then
		return nil
	end
	-- Without its colors and what to press in the window.
	return (tostring(message):gsub("%^x%x%x%x%x%x%x", ""):gsub("%^%d", ""):gsub("\nPress .*", ""):gsub("^Error:%s*", ""))
end

runCallback("OnInit")
runCallback("OnFrame")
local json = require("dkjson")

local function answer(content)
	protocol:write(json.encode(content), "\n")
	protocol:flush()
end

local problem = getError()
if problem then
	answer({ id = 0, error = problem })
	os.exit(1)
end

local build = launcher.main.modes["BUILD"]

-- The numbers a player looks at. Those of a minion count when the skill has one.
local function getNumbers(output)
	local function get(name)
		local value = output[name]
		-- Not a number and infinity can't be written as JSON.
		return type(value) == "number" and value == value and math.abs(value) < 1e15 and value or 0
	end
	local minion = output.Minion and tonumber(output.Minion.CombinedDPS) or 0
	-- For some skills the program adds up a single hit without its poison and the like, instead of what they do in a second.
	local combined = math.max(get("CombinedDPS"), get("TotalDPS") + get("TotalDotDPS"))
	return {
		damage = math.max(get("FullDPS"), combined + (minion == minion and minion or 0)),
		life = get("Life"),
		energyShield = get("EnergyShield"),
		mana = get("Mana"),
		spirit = get("Spirit"),
		freeSpirit = get("SpiritUnreserved"),
		armour = get("Armour"),
		evasion = get("Evasion"),
		hitPool = get("TotalEHP"),
		movement = get("EffectiveMovementSpeedMod"),
		fire = get("FireResist"),
		cold = get("ColdResist"),
		lightning = get("LightningResist"),
		chaos = get("ChaosResist"),
		-- Without the limit, to see what is too much and what a worse item would still leave.
		fireTotal = get("FireResistTotal"),
		coldTotal = get("ColdResistTotal"),
		lightningTotal = get("LightningResistTotal"),
		chaosTotal = get("ChaosResistTotal"),
		maximumFire = get("FireResist") + get("MissingFireResist"),
		maximumCold = get("ColdResist") + get("MissingColdResist"),
		maximumLightning = get("LightningResist") + get("MissingLightningResist"),
		-- What is missing for the gear and the gems.
		strength = math.max(0, get("ReqStr") - get("Str")),
		dexterity = math.max(0, get("ReqDex") - get("Dex")),
		intelligence = math.max(0, get("ReqInt") - get("Int")),
	}
end

local function getGroupName(group)
	local active = group.displaySkillList and group.displaySkillList[group.mainActiveSkill or 1] or group.displaySkillList and group.displaySkillList[1]
	return active and active.activeEffect and active.activeEffect.grantedEffect.name or group.displayLabel
end

local function calculate()
	build.buildFlag = true
	runCallback("OnFrame")
	return getError()
end

-- The passives of weapon sets of a planned character, when some of them are in two sets. The program knows only one set for each, so they are
-- taken for the set that is looked at. Nil when there are none, like for every character with a code.
local setPassives, setInUse

-- Returns whether that changed something.
local function useSet(set)
	if not setPassives or setInUse == set then
		return false
	end
	setInUse = set
	local spec = build.spec
	for _, passive in ipairs(setPassives) do
		local node = spec.nodes[passive.id]
		if node then
			node.alloc = true
			node.allocMode = passive.sets[1]
			for _, other in ipairs(passive.sets) do
				if other == set then
					node.allocMode = set
				end
			end
			spec.allocNodes[passive.id] = node
		end
	end
	spec:BuildAllDependsAndPaths()
	return true
end

-- The damage of each skill, to choose from. Skills without any are left out.
local function getSkills()
	local calcs = build.calcsTab.calcs
	local before = build.mainSocketGroup
	local skills = { }
	for index, group in ipairs(build.skillsTab.socketGroupList) do
		if group.enabled then
			build.mainSocketGroup = index
			useSet(build.skillsTab:GetSocketGroupWeaponSet(group))
			local isFine, output = pcall(function()
				local env = calcs.initEnv(build, "CALCULATOR")
				calcs.perform(env, true)
				return env.player.output
			end)
			local name = getGroupName(group)
			local damage = isFine and getNumbers(output).damage or 0
			if name and damage > 0 then
				table.insert(skills, { index = index, name = (tostring(name):gsub("%^%d", "")), damage = damage })
			end
		end
	end
	build.mainSocketGroup = before
	return skills
end

local function createItem(text)
	local isFine, item = pcall(function() return new("Item"):Item(text) end)
	return isFine and item and item.base and item or nil
end

local questions = { }

-- Without a character, only what doesn't depend on one can be answered.
local hasCharacter = false

-- True while the character is one that only exists as a plan, whose gear changes with every question.
local isPlanned = false

-- Opens a build. Returns what went wrong or nil, and whether its passive tree is an old one.
local function openBuild(xml)
	-- Codes can be older than the program. It asks what to do then, and nobody is there to answer.
	local isOutdated = false
	xml = xml:gsub('targetVersion="[%d_]*"', 'targetVersion="' .. liveTargetVersion .. '"', 1)
	xml = xml:gsub('treeVersion="([%d_]*)"', function(version)
		local file = io.open("TreeData/" .. version .. "/tree.lua")
		if file then
			file:close()
			return nil
		end
		isOutdated = true
		return 'treeVersion="' .. latestTreeVersion .. '"'
	end)
	if GlobalCache and GlobalCache.cachedData then
		wipeGlobalCache()
	end
	local previous = build.spec
	hasCharacter = false
	isPlanned = false
	setPassives, setInUse = nil, nil
	launcher.main:SetMode("BUILD", false, "Sidekick", xml)
	runCallback("OnFrame")
	local message = getError()
	if message or build.spec == previous or not build.calcsTab or not build.calcsTab.mainOutput then
		return message or "The code has no character.", isOutdated
	end

	-- Popups only wait for clicks.
	launcher.main.popups = { }
	return nil, isOutdated
end

-- Loads a character: its code as XML, and what changed since the code was made.
function questions.load(question)
	local message, isOutdated = openBuild(question.xml)
	if message then
		return { error = message }
	end

	if question.level and question.level ~= build.characterLevel then
		build.characterLevel = question.level
		build.characterLevelAutoMode = false
	end
	for slotName, text in pairs(question.items or { }) do
		local slot = build.itemsTab.slots[slotName]
		local item = slot and createItem(text)
		if item then
			build.itemsTab:AddItem(item, true)
			slot:SetSelItemId(item.id)
		end
	end
	for _, taken in ipairs(question.passives or { }) do
		local node = build.spec.nodes[taken.id]
		if node and not node.alloc then
			node.alloc = true
			node.allocMode = taken.set
			build.spec.allocNodes[taken.id] = node
		end
	end
	if question.passives and #question.passives > 0 then
		build.spec:BuildAllDependsAndPaths()
	end
	build.itemsTab:PopulateSlots()
	message = calculate()
	if message then
		return { error = message }
	end

	local skills = getSkills()
	local chosen, best
	for _, skill in ipairs(skills) do
		if skill.name == question.skill then
			chosen = skill.index
		end
		if not best or skill.damage > best.damage then
			best = skill
		end
	end
	local own
	for _, skill in ipairs(skills) do
		if skill.index == build.mainSocketGroup then
			own = skill.index
		end
	end
	build.mainSocketGroup = chosen or own or best and best.index or build.mainSocketGroup
	message = calculate()
	if message then
		return { error = message }
	end
	hasCharacter = true
	return { numbers = getNumbers(build.calcsTab.mainOutput), skills = skills, skill = build.mainSocketGroup, isOutdated = isOutdated }
end

-- The character that is played now has no code, so the last one doesn't count any more.
function questions.forget()
	hasCharacter = false
	isPlanned = false
	return { }
end

-- Takes another skill as the one that counts.
function questions.choose(question)
	build.mainSocketGroup = question.skill
	local message = calculate()
	return message and { error = message } or { numbers = getNumbers(build.calcsTab.mainOutput), skill = build.mainSocketGroup }
end

local function isCompared(slot)
	-- Flasks and charms only work for a moment, so they change none of the numbers. Hidden are slots that the character doesn't have.
	return not slot.slotName:match("^Flask") and not slot.slotName:match("^Charm") and (not slot.nodeId or build.spec.allocNodes[slot.nodeId] ~= nil) and slot:IsShown()
end

-- What the character would have with each of the items instead of the worn one, for every slot it fits in.
function questions.compare(question)
	local itemsTab = build.itemsTab
	local calculator, base = build.calcsTab:GetMiscCalculator()
	local results = { }
	for index, text in ipairs(question.items) do
		local slots = { }
		local item = createItem(text)
		if item then
			for _, slot in ipairs(itemsTab.orderedSlots) do
				if isCompared(slot) and itemsTab:IsItemValidForSlot(item, slot.slotName) then
					-- Like in the program: the enchantment and the runes of the worn item, and full quality, as both are easy to add.
					local tried = createItem(text)
					pcall(itemsTab.CopyAnointsAndAugments, itemsTab, tried, true, false, slot.slotName)
					tried:NormaliseQuality()
					tried:BuildModList()
					local isFine, output = pcall(calculator, { repSlotName = slot.slotName, repItem = tried })
					if isFine and output then
						local worn = itemsTab.items[slot.selItemId]
						table.insert(slots, { slot = slot.slotName, worn = worn and worn.name or nil, numbers = getNumbers(output) })
					else
						print("Could not compare " .. tostring(item.name) .. ": " .. tostring(output))
					end
				end
			end
		end
		results[index] = { slots = setmetatable(slots, { __jsontype = "array" }) }
	end
	return { numbers = getNumbers(base), results = setmetatable(results, { __jsontype = "array" }) }
end

-- Skills that come with an item or a passive are listed in a guide like any other. The program makes them by itself as soon as there is
-- something that gives them, and takes over the gems of the guide then. Until that they do nothing.
local grantedLabel = "granted"

-- Loads a character that only exists as a plan, without any gear.
function questions.plan(question)
	-- The program has its own numbers for the classes, which are only in the tree.
	local class = launcher.main:LoadTree(latestTreeVersion).classNameMap[question.class]
	if not class then
		return { error = "Unknown class " .. tostring(question.class) .. "." }
	end
	local number = launcher.main:LoadTree(latestTreeVersion).classes[class].integerId
	local message, isOutdated = openBuild((question.xml:gsub('classInternalId=""', 'classInternalId="' .. number .. '"', 1)))
	if message then
		return { error = message }
	end

	-- What quests give are passives without a connection. A choice has its options in the same order as the data of the app.
	local rewards = { }
	for _, reward in ipairs(question.rewards or { }) do
		rewards[reward.id] = reward.option
	end
	local spec = build.spec
	for id, node in pairs(spec.nodes) do
		local option = node.isQuestReward and rewards[node.stringId]
		if option then
			local choice = node.options and node.options[option + 1]
			if choice then
				spec:SwitchVariantNode(id, choice.effectId)
			end
			if choice or not node.isMultipleChoiceVariant then
				node.alloc = true
				node.allocMode = 0
				spec.allocNodes[id] = node
			end
		end
	end
	spec:BuildAllDependsAndPaths()
	setPassives = question.shared and #question.shared > 0 and question.shared or nil
	message = calculate()
	if message then
		return { error = message }
	end
	hasCharacter = true
	isPlanned = true
	return { isOutdated = isOutdated }
end

local function wear(items)
	local itemsTab = build.itemsTab
	for _, slot in ipairs(itemsTab.orderedSlots) do
		if not slot.nodeId and slot.selItemId ~= 0 then
			itemsTab:DeleteItem(itemsTab.items[slot.selItemId], true)
		end
	end
	-- The main hand comes first in the list, and decides what fits the other one.
	local left = { }
	for _, slot in ipairs(itemsTab.orderedSlots) do
		local text = items[slot.slotName]
		if text and text ~= "" then
			local item = createItem(text)
			if item and itemsTab:IsItemValidForSlot(item, slot.slotName) then
				item:NormaliseQuality()
				itemsTab:AddItem(item, true)
				slot:SetSelItemId(item.id)
			else
				table.insert(left, slot.slotName)
			end
		end
	end
	itemsTab:PopulateSlots()
	return left
end

-- Puts on exactly this gear, and takes the skill that counts.
function questions.wear(question)
	if not isPlanned then
		return { error = "There is no planned character." }
	end
	local left = wear(question.items or { })
	local groups = build.skillsTab.socketGroupList
	for _, group in ipairs(groups) do
		if group.label == grantedLabel then
			group.enabled = true
		end
	end
	local message = calculate()
	local isChanged = false
	for _, group in ipairs(groups) do
		if group.label == grantedLabel and not group.source then
			group.enabled = false
			isChanged = true
		end
	end

	local wanted = question.skill and question.skill:lower()
	local named = { }
	for index, group in ipairs(groups) do
		local name = group.enabled and getGroupName(group)
		if name and tostring(name):gsub("%^%d", ""):lower() == wanted then
			table.insert(named, index)
		end
	end
	-- Trying all skills takes long, so only when they are asked for or it isn't clear which one is meant.
	local skills = (question.all or #named ~= 1) and getSkills() or nil
	local chosen = named[1]
	local best, isBestOwn = 0, false
	for _, skill in ipairs(skills or { }) do
		if #named == 0 or skill.name:lower() == wanted then
			-- Nobody follows a guide to use the plain attack of a weapon, which can look stronger as long as supports are missing.
			local group = groups[skill.index]
			local isOwn = not group.source or group.label == grantedLabel
			if isOwn and not isBestOwn or isOwn == isBestOwn and skill.damage > best then
				chosen, best, isBestOwn = skill.index, skill.damage, isOwn
			end
		end
	end
	if chosen and chosen ~= build.mainSocketGroup then
		build.mainSocketGroup = chosen
		isChanged = true
	end
	if useSet(build.skillsTab:GetSocketGroupWeaponSet(groups[build.mainSocketGroup])) then
		isChanged = true
	end
	if not message and isChanged then
		message = calculate()
	end
	if message then
		return { error = message }
	end
	return {
		numbers = getNumbers(build.calcsTab.mainOutput),
		skills = skills and setmetatable(skills, { __jsontype = "array" }),
		skill = build.mainSocketGroup,
		left = setmetatable(left, { __jsontype = "array" }),
	}
end

-- Whether the item in the off hand can stay there with another one in the main hand.
local function fitsMainHand(slot, item)
	local itemsTab = build.itemsTab
	local offHand = itemsTab.slots[(slot.slotName:gsub("^Weapon 1", "Weapon 2"))]
	local other = itemsTab.items[offHand.selItemId]
	if not other then
		return true, offHand
	end
	-- Asked as if it was in the hand already, with a number that no other item has.
	local set = setmetatable({ [slot.slotName] = { selItemId = item and -1 or 0 } }, { __index = itemsTab.activeItemSet })
	itemsTab.items[-1] = item
	local isFitting = itemsTab:IsItemValidForSlot(other, offHand.slotName, set)
	itemsTab.items[-1] = nil
	return isFitting, offHand
end

-- What the planned character would have with each of the items in one slot. An empty text is the empty slot.
function questions.try(question)
	if not isPlanned then
		return { error = "There is no planned character." }
	end
	local itemsTab = build.itemsTab
	local slot = itemsTab.slots[question.slot]
	local results = { }
	local isThere = slot and (slot.weaponSet and slot.weaponSet <= itemsTab:GetWeaponSetCount() or not slot.weaponSet and slot:IsShown())
	local calculator = build.calcsTab:GetMiscCalculator()
	for index, text in ipairs(question.items) do
		local item = text ~= "" and createItem(text) or nil
		results[index] = setmetatable({ }, { __jsontype = "object" })
		if isThere and (text == "" or item and itemsTab:IsItemValidForSlot(item, slot.slotName)) then
			if item then
				item:NormaliseQuality()
				item:BuildModList()
			end
			local isFitting, offHand = true, nil
			if slot.slotName:match("^Weapon 1") then
				isFitting, offHand = fitsMainHand(slot, item)
			end
			local kept = offHand and offHand.selItemId
			if not isFitting then
				offHand.selItemId = 0
			end
			local isFine, output = pcall(calculator, { repSlotName = slot.slotName, repItem = item })
			if not isFitting then
				offHand.selItemId = kept
			end
			if isFine and output then
				results[index].numbers = getNumbers(output)
			else
				print("Could not try " .. tostring(item and item.name) .. ": " .. tostring(output))
			end
		end
	end
	return { results = setmetatable(results, { __jsontype = "array" }) }
end

local function getSignature(line)
	return (line:gsub("%(%-?[%d%.]+%-%-?[%d%.]+%)", "#"):gsub("%d+%.?%d*", "#"):gsub("[%+%-]#", "#"):lower())
end

-- Whether the numbers of a line on an item can come from a line of a modifier like "+(5-8) to Strength".
local function isInRange(line, modLine)
	local numbers = { }
	for number in line:gmatch("%d+%.?%d*") do
		table.insert(numbers, tonumber(number))
	end
	local index = 0
	local isFitting = true
	for low, high, single in modLine:gsub("%(%-?([%d%.]+)%-%-?([%d%.]+)%)", "<%1;%2>"):gmatch("<?([%d%.]+);?([%d%.]*)(>?)") do
		index = index + 1
		local least, most = tonumber(low), tonumber(high) or tonumber(low)
		local value = numbers[index]
		if value and least and most and (value < math.min(least, most) or value > math.max(least, most)) then
			isFitting = false
		end
	end
	return isFitting
end

local function getModLines(mod)
	local lines = { }
	for _, line in ipairs(mod) do
		for part in line:gmatch("[^\n]+") do
			table.insert(lines, part)
		end
	end
	return lines
end

-- Whether a modifier can be on an item without anything special. The Genesis Tree gives rings and amulets more, but only those it makes.
local function canAppear(item, mod)
	for index, key in ipairs(mod.weightKey or { }) do
		if item.base.tags[key] and not key:match("^genesis_tree") then
			return (mod.weightVal[index] or 0) > 0
		end
	end
	return false
end

-- Finds out which modifiers an item has. The game only says it when the item was copied together with its tiers. Otherwise its lines
-- are compared with everything that can be on it, which is nearly always clear.
local function findModifiers(item)
	local found = { Prefix = 0, Suffix = 0, groups = { }, isGuess = false }
	local function take(mod)
		found[mod.type] = (found[mod.type] or 0) + 1
		found.groups[mod.group] = true
	end
	for _, list in ipairs({ item.prefixes, item.suffixes }) do
		for _, affix in ipairs(list) do
			local mod = affix.modId and affix.modId ~= "None" and item.affixes[affix.modId]
			if mod then
				take(mod)
			end
		end
	end

	local lines = { }
	for _, modLine in ipairs(item.explicitModLines) do
		table.insert(lines, modLine.line)
	end
	if found.Prefix + found.Suffix > 0 then
		-- Those the program doesn't know, like the ones of an omen, still need a place.
		local known = 0
		for _, list in ipairs({ item.prefixes, item.suffixes }) do
			for _, affix in ipairs(list) do
				local mod = affix.modId and affix.modId ~= "None" and item.affixes[affix.modId]
				known = known + (mod and #getModLines(mod) or 0)
			end
		end
		for _ = known + 1, #lines do
			local kind = found.Prefix < found.Suffix and "Prefix" or "Suffix"
			found[kind] = found[kind] + 1
			found.isGuess = true
		end
		return found
	end

	local pools = { item.affixes, data.itemMods.Desecrated or { } }
	local isUsed = { }
	for _, wantsMany in ipairs({ true, false }) do
		for _, pool in ipairs(pools) do
			for _, mod in pairs(pool) do
				local modLines = getModLines(mod)
				if mod.type and mod.type ~= "" and (#modLines > 1) == wantsMany and not found.groups[mod.group] then
					local places, isTaken = { }, { }
					for _, modLine in ipairs(modLines) do
						for index, line in ipairs(lines) do
							if not isUsed[index] and not isTaken[index] and getSignature(line) == getSignature(modLine) and isInRange(line, modLine) then
								isTaken[index] = true
								table.insert(places, index)
								break
							end
						end
					end
					if #places == #modLines and (pool ~= item.affixes or canAppear(item, mod) or not wantsMany) then
						for _, index in ipairs(places) do
							isUsed[index] = true
						end
						take(mod)
					end
				end
			end
		end
	end
	for index in ipairs(lines) do
		if not isUsed[index] then
			local kind = found.Prefix < found.Suffix and "Prefix" or "Suffix"
			found[kind] = found[kind] + 1
			found.isGuess = true
		end
	end
	return found
end

-- The item with something changed, ready to be tried.
local function change(text, slot, action)
	local item = createItem(text)
	if slot then
		pcall(build.itemsTab.CopyAnointsAndAugments, build.itemsTab, item, false, false, slot.slotName)
	end
	item:NormaliseQuality()
	if action then
		action(item)
	end
	item:BuildAndParseRaw()
	item:BuildModList()
	return item
end

local function addModifier(item, mod)
	for _, line in ipairs(getModLines(mod)) do
		table.insert(item.explicitModLines, { line = line, range = 0.5, modTags = mod.modTags, [mod.type] = true })
	end
end

-- The slot where the item is worth the most for the character, and what the character has with it.
local function findSlot(text)
	if not hasCharacter then
		return nil
	end
	local calculator, base = build.calcsTab:GetMiscCalculator()
	local best, bestOutput, bestWorth
	local item = createItem(text)
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		if isCompared(slot) and build.itemsTab:IsItemValidForSlot(item, slot.slotName) then
			local isFine, output = pcall(calculator, { repSlotName = slot.slotName, repItem = change(text, slot) })
			if isFine and output then
				local numbers, now = getNumbers(output), getNumbers(base)
				local worth = (now.damage > 0 and numbers.damage / now.damage or 0) + (now.hitPool > 0 and numbers.hitPool / now.hitPool or 0)
				if not best or worth > bestWorth then
					best, bestOutput, bestWorth = slot, numbers, worth
				end
			end
		end
	end
	return best, bestOutput, base and getNumbers(base), calculator
end

local function try(calculator, slot, text, action)
	if not slot then
		return nil
	end
	local isFine, output = pcall(function()
		return calculator({ repSlotName = slot.slotName, repItem = change(text, slot, action) })
	end)
	if isFine and output then
		local numbers = getNumbers(output)
		return { damage = numbers.damage, hitPool = numbers.hitPool, life = numbers.life, energyShield = numbers.energyShield }
	end
	return nil
end

-- Everything that can still be added to an item, and what the character would have with it.
function questions.craft(question)
	local item = createItem(question.text)
	if not item or not item.affixes or not item.base then
		return { error = "Not an item that can be crafted." }
	end
	local slot, with, now, calculator = findSlot(question.text)
	local found = findModifiers(item)
	local level = item.itemLevel or 100
	local groups = { }
	for id, mod in pairs(item.affixes) do
		if (mod.type == "Prefix" or mod.type == "Suffix") and (mod.level or 1) <= level and not found.groups[mod.group] and canAppear(item, mod) then
			local key = mod.type .. mod.group
			groups[key] = groups[key] or { }
			table.insert(groups[key], { id = id, mod = mod })
		end
	end
	local modifiers = { }
	for _, tiers in pairs(groups) do
		table.sort(tiers, function(a, b) return a.mod.level < b.mod.level or a.mod.level == b.mod.level and a.id < b.id end)
		-- Trying every tier takes long. What is between the lowest, the middle and the best follows from them.
		local tried = { }
		for _, index in ipairs({ 1, math.ceil(#tiers / 2), #tiers }) do
			tried[index] = tried[index] or try(calculator, slot, question.text, function(changed) addModifier(changed, tiers[index].mod) end)
		end
		for index, tier in ipairs(tiers) do
			table.insert(modifiers, {
				id = tier.id,
				type = tier.mod.type,
				group = tier.mod.group,
				tier = #tiers - index + 1,
				level = tier.mod.level,
				text = table.concat(getModLines(tier.mod), ", "),
				numbers = tried[index],
			})
		end
	end
	return {
		place = slot and slot.slotName or nil,
		now = now,
		with = with,
		prefixes = found.Prefix,
		suffixes = found.Suffix,
		isGuess = found.isGuess,
		-- The program only counts them for items that were copied together with their tiers.
		most = item.base.type == "Jewel" and 2 or 3,
		itemLevel = item.itemLevel,
		modifiers = setmetatable(modifiers, { __jsontype = "array" }),
	}
end

-- What fills the empty sockets of an item the best.
function questions.runes(question)
	local item = createItem(question.text)
	if not item then
		return { error = "Not an item." }
	end
	local empty = { }
	for index = 1, item.itemSocketCount or 0 do
		local name = item.runes[index]
		if not name or name == "None" then
			table.insert(empty, index)
		end
	end
	if #item.runeModLines > 0 and #empty == (item.itemSocketCount or 0) then
		-- Something is in there that the program doesn't know.
		empty = { }
	end
	local slot, with, now, calculator = findSlot(question.text)
	local runes = { }
	if #empty > 0 then
		for _, rune in ipairs(build.itemsTab:GetValidRunesForItem(item)) do
			if rune.name and rune.name ~= "None" and not rune.isSocketBound then
				local count = rune.limit == 1 and 1 or #empty
				local numbers = try(calculator, slot, question.text, function(changed)
					for index = 1, count do
						changed.runes[empty[index]] = rune.name
					end
					changed:UpdateRunes()
				end)
				table.insert(runes, { name = rune.name, text = rune.label, count = count, numbers = numbers })
			end
		end
	end
	return { place = slot and slot.slotName or nil, now = now, with = with, empty = #empty, runes = setmetatable(runes, { __jsontype = "array" }) }
end

-- What the essences would make of a magic item. Each of them adds one modifier for sure.
function questions.essences(question)
	local item = createItem(question.text)
	if not item then
		return { error = "Not an item." }
	end
	local slot, with, now, calculator = findSlot(question.text)
	local found = findModifiers(item)
	local essences = { }
	for _, essence in pairs(data.essences) do
		local id = essence.mods and (essence.mods[item.base.type] or essence.mods[(item.base.type:gsub(" ", ""))])
		local mod = id and (item.affixes[id] or data.itemMods.Exclusive[id])
		if mod and not found.groups[mod.group] and not essence.name:match("^Perfect") and (found[mod.type] or 0) < 3 then
			table.insert(essences, {
				name = essence.name,
				text = table.concat(getModLines(mod), ", "),
				numbers = try(calculator, slot, question.text, function(changed)
					changed.rarity = "RARE"
					changed.title = "Crafted"
					changed.namePrefix, changed.nameSuffix = "", ""
					addModifier(changed, mod)
				end),
			})
		end
	end
	return { place = slot and slot.slotName or nil, now = now, with = with, essences = setmetatable(essences, { __jsontype = "array" }) }
end

answer({ id = 0, version = launcher.versionNumber, tree = latestTreeVersion })
for line in io.lines() do
	local question = json.decode(line)
	if question and question["do"] == "stop" then
		break
	end
	local ask = question and questions[question["do"]]
	if ask then
		local isFine, result = xpcall(function() return ask(question) end, debug.traceback)
		getError()
		if not isFine then
			result = { error = tostring(result) }
		end
		result.id = question.id
		answer(result)
		collectgarbage("step", 2000)
	end
end
