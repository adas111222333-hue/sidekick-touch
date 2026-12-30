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

-- The program frees a skill from its weapon set while no weapon fits it. A planned character starts without any gear, and would lose what the
-- guide says about its skills.
local function keepWeaponSets()
	local class = common.classes.SkillsTab
	if class then
		class.ReconcileSocketGroupWeaponSets = function() return false end
	end
end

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
	local name = active and active.activeEffect and active.activeEffect.grantedEffect.name or group.displayLabel
	-- The game calls the gem "Skeletal Arsonist", and only the program adds a word to it.
	return name and (tostring(name):gsub("%^%d", ""):gsub(" Minion$", ""))
end

local function calculate()
	build.buildFlag = true
	runCallback("OnFrame")
	return getError()
end

-- What the player does: the skill that counts, and the strongest skill of the other weapon set when both are used. Each has the group of
-- its gems and the weapon set it is used with, because that set decides which weapons and which passives work.
local focus = { }

-- Below this part of the main damage, a skill of the other set is only there for its effect. That is little, because a skill that clears a map can look
-- weak next to one for bosses.
local otherShare = 0.01

-- The weapon set the guide uses each skill with, by its name. The code of a played character often doesn't say it. Then the better set would count, and
-- that can be another one with every item that is tried.
local wantedSets = { }

-- When a skill does less than this part with the weapon set of the guide, the player has the sets the other way round.
local wantedShare = 0.7

local function indexOf(group)
	for index, other in ipairs(build.skillsTab.socketGroupList) do
		if other == group then
			return index
		end
	end
	return nil
end

-- Makes a skill the one that everything is worked out for.
local function useSkill(part)
	build.itemsTab.activeItemSet.weaponSet = part.set
	build.mainSocketGroup = indexOf(part.group) or build.mainSocketGroup
end

local function createEnv(override)
	local env = build.calcsTab.calcs.initEnv(build, "CALCULATOR", override and copyTable(override, true) or nil)
	env.triggerSourceCache = { }
	return env
end

-- The environment of the other weapon set that comes with the one of the main skill, with the wanted skill in it. Saves half of the work.
local function getPaired(env, part)
	local paired = env.weaponSetEnvs and env.weaponSetEnvs[part.set]
	if not paired then
		return nil
	end
	local wanted, count = part.group.mainActiveSkill or 1, 0
	for _, skill in ipairs(paired.player.activeSkillList) do
		if skill.socketGroup == part.group then
			count = count + 1
			paired.player.mainSkill = count <= wanted and skill or paired.player.mainSkill
		end
	end
	if count == 0 then
		return nil
	end
	paired.triggerSourceCache = env.triggerSourceCache
	return paired
end

-- What both weapon sets have to have, so the worse one counts: a hit doesn't wait for the better one.
local weakest = { "hitPool", "fire", "cold", "lightning", "chaos", "fireTotal", "coldTotal", "lightningTotal", "chaosTotal" }
local mostMissing = { "strength", "dexterity", "intelligence" }

-- The numbers of the character with something changed, for the main skill and the one of the other weapon set.
local function evaluate(override)
	local calcs = build.calcsTab.calcs
	useSkill(focus[1])
	local env = createEnv(override)
	calcs.perform(env)
	local numbers = getNumbers(env.player.output)
	local part = focus[2]
	if part then
		local paired = getPaired(env, part)
		if not paired then
			useSkill(part)
			paired = createEnv(override)
			useSkill(focus[1])
		end
		calcs.perform(paired)
		local other = getNumbers(paired.player.output)
		numbers.otherDamage = other.damage
		numbers.mainHitPool, numbers.otherHitPool = numbers.hitPool, other.hitPool
		for _, name in ipairs(weakest) do
			numbers[name] = math.min(numbers[name], other[name])
		end
		for _, name in ipairs(mostMissing) do
			numbers[name] = math.max(numbers[name], other[name])
		end
	end
	return numbers
end

-- The same as a question that can fail: the numbers, or nil and what went wrong.
local function tryEvaluate(override)
	local isFine, result = pcall(evaluate, override)
	if isFine then
		return result
	end
	pcall(useSkill, focus[1])
	return nil, result
end

-- Whether the second weapon set has anything of its own.
local function usesSets()
	local itemsTab = build.itemsTab
	for _, name in ipairs({ "Weapon 1 Swap", "Weapon 2 Swap" }) do
		if itemsTab.slots[name] and itemsTab.slots[name].selItemId ~= 0 then
			return true
		end
	end
	return false
end

-- Whether nobody would choose it: the plain attacks of weapons and what items do by themselves. Skills that a guide lists are always chosen.
local grantedLabel = "granted"
local function isOwn(group)
	return not group.source or group.label == grantedLabel
end

-- The damage of each skill with the weapon set it is used with, to choose from. Skills without any are left out. One that works with both
-- sets is taken with the better one, and has no set when that makes no difference.
local function getSkills()
	local calcs = build.calcsTab.calcs
	local before, setBefore = build.skillsTab.socketGroupList[build.mainSocketGroup], build.itemsTab.activeItemSet.weaponSet
	local hasSets = usesSets()
	local groups = { }
	for _, group in ipairs(build.skillsTab.socketGroupList) do
		if group.enabled then
			table.insert(groups, group)
		end
	end
	local skills = { }
	for _, group in ipairs(groups) do
		local sets = { }
		for set = 1, 3 do
			-- The list says it for all three sets, also when there are only two.
			if group["set" .. set] ~= false and set <= build.itemsTab:GetWeaponSetCount() then
				table.insert(sets, set)
			end
		end
		local isFree = #sets > 1 or #sets == 0
		if not hasSets and isFree then
			sets = { 1 }
		end
		local best, bestSet, worst = 0, nil, nil
		local damages = { }
		for _, set in ipairs(sets) do
			local isFine, damage = pcall(function()
				useSkill({ group = group, set = set })
				local env = createEnv()
				calcs.perform(env, true)
				return getNumbers(env.player.output).damage
			end)
			damage = isFine and damage or 0
			damages[set] = damage
			if not bestSet or damage > best then
				best, bestSet = damage, set
			end
			worst = math.min(worst or damage, damage)
		end
		local index = indexOf(group)
		local name = index and getGroupName(group)
		if name and best > 0 then
			name = tostring(name):gsub("%^%d", "")
			local set = isFree and worst > 0.995 * best and 0 or bestSet
			local wanted = isFree and hasSets and isOwn(group) and wantedSets[name:lower()]
			if wanted and (damages[wanted] or 0) >= wantedShare * best then
				best, set = damages[wanted], wanted
			end
			table.insert(skills, { index = index, name = name, damage = best, set = set, isGranted = not isOwn(group) })
		end
	end
	build.itemsTab.activeItemSet.weaponSet = setBefore
	build.mainSocketGroup = indexOf(before) or build.mainSocketGroup
	return skills
end

-- The strongest skill of the other weapon set that is worth to be counted, or nil. A name asks for that one, an empty one for none.
local function findOther(skills, main, wanted)
	if wanted == "" or main.set == 0 then
		return nil
	end
	local best
	for _, skill in ipairs(skills) do
		local isWanted
		if wanted then
			isWanted = skill.name:lower() == wanted
		else
			isWanted = skill.damage >= otherShare * main.damage and isOwn(build.skillsTab.socketGroupList[skill.index])
		end
		if isWanted and skill.set ~= 0 and skill.set ~= main.set and (not best or skill.damage > best.damage) then
			best = skill
		end
	end
	return best
end

local function setFocus(main, other)
	local groups = build.skillsTab.socketGroupList
	focus = { { group = groups[main.index], set = main.set == 0 and 1 or main.set } }
	if other then
		focus[2] = { group = groups[other.index], set = other.set }
	end
	useSkill(focus[1])
end

-- The skills of the character that was loaded, to choose another one of them.
local knownSkills = { }

-- What the played character wears, by the text the game would copy. The code says more about these items, like which runes are in them.
local originals = { }

-- The texts of everything the played character wears. That is taken as it is, and new things get full quality, which is easy to add.
local wornTexts = { }

-- True while the plan is the played character with other gear.
local isReplanned = false

local function createItem(text)
	text = originals[text] or text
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
	isReplanned = false
	originals = { }
	wornTexts = { }
	focus = { }
	knownSkills = { }
	wantedSets = { }
	keepWeaponSets()
	launcher.main:SetMode("BUILD", false, "Sidekick", xml)
	keepWeaponSets()
	runCallback("OnFrame")
	local message = getError()
	if message or build.spec == previous or not build.calcsTab or not build.calcsTab.mainOutput then
		return message or "The code has no character.", isOutdated
	end

	-- Popups only wait for clicks.
	launcher.main.popups = { }
	return nil, isOutdated
end

-- Takes a skill as the one that counts, together with the one of the other weapon set.
local function choose(main, isOutdated)
	local other = findOther(knownSkills, main)
	setFocus(main, other)
	local message = calculate()
	local numbers
	if not message then
		numbers, message = tryEvaluate()
	end
	if not numbers then
		return { error = tostring(message) }
	end
	hasCharacter = true
	return {
		numbers = numbers,
		skills = setmetatable(knownSkills, { __jsontype = "array" }),
		skill = main.index,
		set = main.set,
		other = other and other.index or 0,
		isOutdated = isOutdated,
	}
end

local function rememberSets(sets)
	wantedSets = { }
	for name, set in pairs(sets or { }) do
		wantedSets[name:lower()] = set
	end
end

-- Ties each skill to the weapon set it is used with now. Only then the numbers with other gear can be compared.
local function fixSets()
	if not usesSets() then
		return
	end
	for _, skill in ipairs(getSkills()) do
		local group = build.skillsTab.socketGroupList[skill.index]
		if skill.set ~= 0 and isOwn(group) then
			for set = 1, 3 do
				group["set" .. set] = set == skill.set
			end
		end
	end
end

local function setLevel(level)
	if level and level ~= build.characterLevel then
		build.characterLevel = level
		build.characterLevelAutoMode = false
	end
end

local function rememberWorn(texts)
	for _, text in ipairs(texts or { }) do
		wornTexts[text] = true
	end
end

-- Passives that were taken since the code was made.
local function takePassives(passives)
	for _, taken in ipairs(passives or { }) do
		local node = build.spec.nodes[taken.id]
		if node and not node.alloc then
			node.alloc = true
			node.allocMode = taken.set
			build.spec.allocNodes[taken.id] = node
		end
	end
	if passives and #passives > 0 then
		build.spec:BuildAllDependsAndPaths()
	end
end

-- The player's own mark of what counts would hide the skill that is chosen here.
local function forgetMarks()
	for _, group in ipairs(build.skillsTab.socketGroupList) do
		group.includeInFullDPS = false
	end
end

-- Puts on what the player changed since the code was made.
local function putOn(items)
	for slotName, text in pairs(items or { }) do
		local slot = build.itemsTab.slots[slotName]
		local item = slot and createItem(text)
		if item then
			build.itemsTab:AddItem(item, true)
			slot:SetSelItemId(item.id)
		end
	end
end

-- Loads a character: its code as XML, and what changed since the code was made.
function questions.load(question)
	local message, isOutdated = openBuild(question.xml)
	if message then
		return { error = message }
	end

	rememberSets(question.sets)
	setLevel(question.level)
	putOn(question.items)
	takePassives(question.passives)
	build.itemsTab:PopulateSlots()
	message = calculate()
	if message then
		return { error = message }
	end

	forgetMarks()
	local own = build.skillsTab.socketGroupList[build.mainSocketGroup]
	local skills = getSkills()
	local chosen, best, current
	for _, skill in ipairs(skills) do
		if skill.name == question.skill and (not chosen or skill.damage > chosen.damage) then
			chosen = skill
		end
		if not best or skill.damage > best.damage then
			best = skill
		end
		if build.skillsTab.socketGroupList[skill.index] == own then
			current = skill
		end
	end
	local main = chosen or current or best or { index = build.mainSocketGroup, set = build.itemsTab.activeItemSet.weaponSet, damage = 0 }
	knownSkills = skills
	return choose(main, isOutdated)
end

-- The character that is played now has no code, so the last one doesn't count any more.
function questions.forget()
	hasCharacter = false
	isPlanned = false
	return { }
end

-- Takes another skill as the one that counts.
function questions.choose(question)
	for _, skill in ipairs(knownSkills) do
		if skill.index == question.skill then
			return choose(skill)
		end
	end
	return { error = "There is no such skill." }
end

local function isCompared(slot)
	-- Flasks and charms only work for a moment, so they change none of the numbers. Hidden are slots that the character doesn't have.
	if slot.slotName:match("^Flask") or slot.slotName:match("^Charm") or slot.nodeId and build.spec.allocNodes[slot.nodeId] == nil then
		return false
	end
	if slot.weaponSet then
		-- The weapons of a set count when a skill is used with it, whichever set is in the hands right now.
		for _, part in ipairs(focus) do
			if part.set == slot.weaponSet then
				return true
			end
		end
		return slot.selItemId ~= 0 and slot.weaponSet <= build.itemsTab:GetWeaponSetCount()
	end
	return slot:IsShown()
end

-- What the character would have with each of the items instead of the worn one, for every slot it fits in.
function questions.compare(question)
	local itemsTab = build.itemsTab
	local base, problem = tryEvaluate()
	if not base then
		return { error = tostring(problem) }
	end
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
					local numbers, message = tryEvaluate({ repSlotName = slot.slotName, repItem = tried })
					if numbers then
						local worn = itemsTab.items[slot.selItemId]
						table.insert(slots, { slot = slot.slotName, worn = worn and worn.name or nil, numbers = numbers })
					else
						print("Could not compare " .. tostring(item.name) .. ": " .. tostring(message))
					end
				end
			end
		end
		results[index] = { slots = setmetatable(slots, { __jsontype = "array" }) }
	end
	return { numbers = base, results = setmetatable(results, { __jsontype = "array" }) }
end

-- Skills that come with an item or a passive are listed in a guide like any other. The program makes them by itself as soon as there is
-- something that gives them, and takes over the gems of the guide then. Until that they do nothing. They have the label "granted".

-- Loads the character that is played to try other gear on it. Its passives, gems and jewels stay, and what it wears is said later.
function questions.replan(question)
	local message, isOutdated = openBuild(question.xml)
	if message then
		return { error = message }
	end
	rememberWorn(question.wornTexts)
	for slotName, text in pairs(question.unchanged or { }) do
		local slot = build.itemsTab.slots[slotName]
		local item = slot and build.itemsTab.items[slot.selItemId]
		local isFine, raw = pcall(function() return item and item:BuildRaw() end)
		if isFine and raw then
			originals[text] = raw
		end
	end
	setLevel(question.level)
	putOn(question.items)
	takePassives(question.passives)
	build.itemsTab:PopulateSlots()
	forgetMarks()
	message = calculate()
	if message then
		return { error = message }
	end
	rememberSets(question.sets)
	fixSets()
	hasCharacter = true
	isPlanned = true
	isReplanned = true
	return { isOutdated = isOutdated }
end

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

	rememberWorn(question.wornTexts)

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
	-- The program knows only one weapon set for each passive. One that is taken for both works all the time, like the others.
	for _, id in ipairs(question.shared or { }) do
		if spec.nodes[id] then
			spec.nodes[id].allocMode = 0
		end
	end
	spec:BuildAllDependsAndPaths()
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
		-- Nobody plans flasks and charms, so a played character keeps its own.
		local isKept = isReplanned and not items[slot.slotName] and (slot.slotName:match("^Flask") or slot.slotName:match("^Charm"))
		if not slot.nodeId and slot.selItemId ~= 0 and not isKept then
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
				if not wornTexts[text] then
					item:NormaliseQuality()
				end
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

	if message then
		return { error = message }
	end
	local wanted = question.skill and question.skill:lower()
	local wantedOther = question.other and question.other:lower()
	local function find(name)
		local found, count = nil, 0
		for index, group in ipairs(groups) do
			local groupName = group.enabled and getGroupName(group)
			if groupName and tostring(groupName):gsub("%^%d", ""):lower() == name then
				found, count = index, count + 1
			end
		end
		return count == 1 and found or nil
	end
	-- One weapon set is clear without trying it.
	local function getOnlySet(index)
		local only
		for set = 1, 2 do
			if index and groups[index]["set" .. set] ~= false then
				if only then
					return nil
				end
				only = set
			end
		end
		return only
	end
	local mainIndex, otherIndex = find(wanted), wantedOther and wantedOther ~= "" and find(wantedOther) or nil
	local mainSet, otherSet = getOnlySet(mainIndex), getOnlySet(otherIndex)

	-- Trying all skills takes long, so only when they are asked for or it isn't clear which ones are meant.
	local isClear = mainIndex and mainSet and wantedOther and (wantedOther == "" or otherIndex and otherSet and otherSet ~= mainSet)
	local skills = (question.all or not isClear) and getSkills() or nil
	local main, other
	if skills then
		local isBestOwn, hasWanted = false, false
		for _, skill in ipairs(skills) do
			hasWanted = hasWanted or skill.name:lower() == wanted
		end
		for _, skill in ipairs(skills) do
			if not hasWanted or skill.name:lower() == wanted then
				-- Nobody follows a guide to use the plain attack of a weapon, which can look stronger as long as supports are missing.
				local isThisOwn = isOwn(groups[skill.index])
				if not main or isThisOwn and not isBestOwn or isThisOwn == isBestOwn and skill.damage > main.damage then
					main, isBestOwn = skill, isThisOwn
				end
			end
		end
		-- Without the right weapon a skill does nothing, and is still the one that counts.
		if not hasWanted and mainIndex then
			main = { index = mainIndex, set = mainSet or 0, damage = 0 }
		end
		main = main or { index = build.mainSocketGroup, set = 0, damage = 0 }
		other = findOther(skills, main, wantedOther)
		if not other and otherIndex and otherSet and otherSet ~= main.set then
			other = { index = otherIndex, set = otherSet, damage = 0 }
		end
	else
		main = { index = mainIndex, set = mainSet }
		other = otherIndex and { index = otherIndex, set = otherSet } or nil
	end
	setFocus(main, other)
	message = isChanged and calculate() or nil
	local numbers
	if not message then
		numbers, message = tryEvaluate()
	end
	if not numbers then
		return { error = tostring(message) }
	end
	return {
		numbers = numbers,
		skills = skills and setmetatable(skills, { __jsontype = "array" }),
		skill = main.index,
		set = main.set,
		other = other and other.index or 0,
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
	for index, text in ipairs(question.items) do
		local item = text ~= "" and createItem(text) or nil
		results[index] = setmetatable({ }, { __jsontype = "object" })
		if isThere and (text == "" or item and itemsTab:IsItemValidForSlot(item, slot.slotName)) then
			if item and not wornTexts[text] then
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
			local numbers, message = tryEvaluate({ repSlotName = slot.slotName, repItem = item })
			if not isFitting then
				offHand.selItemId = kept
			end
			if numbers then
				results[index].numbers = numbers
			else
				print("Could not try " .. tostring(item and item.name) .. ": " .. tostring(message))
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

-- One number to compare: damage of both weapon sets and toughness, like NumbersChange.cs does it.
local function getWorth(numbers, now)
	local damage = now.damage > 0 and numbers.damage / now.damage or 0
	if now.otherDamage and now.otherDamage > 0 and numbers.otherDamage then
		damage = damage ^ (2 / 3) * (numbers.otherDamage / now.otherDamage) ^ (1 / 3)
	end
	return damage + (now.hitPool > 0 and numbers.hitPool / now.hitPool or 0)
end

-- The slot where the item is worth the most for the character, and what the character has with it.
local function findSlot(text)
	if not hasCharacter then
		return nil
	end
	local now = tryEvaluate()
	if not now then
		return nil
	end
	local best, bestNumbers, bestWorth
	local item = createItem(text)
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		if isCompared(slot) and build.itemsTab:IsItemValidForSlot(item, slot.slotName) then
			local numbers = tryEvaluate({ repSlotName = slot.slotName, repItem = change(text, slot) })
			if numbers then
				local worth = getWorth(numbers, now)
				if not best or worth > bestWorth then
					best, bestNumbers, bestWorth = slot, numbers, worth
				end
			end
		end
	end
	return best, bestNumbers, now
end

local function try(slot, text, action)
	if not slot then
		return nil
	end
	local isFine, changed = pcall(change, text, slot, action)
	return isFine and tryEvaluate({ repSlotName = slot.slotName, repItem = changed }) or nil
end

-- The slot an item is for: the one that was asked for, else the best one.
local function getPlace(question)
	local slot = question.slot and build.itemsTab.slots[question.slot]
	if not slot then
		return findSlot(question.text)
	end
	local now = hasCharacter and tryEvaluate() or nil
	return slot, now and try(slot, question.text), now
end

-- Everything that can still be added to an item, and what the character would have with it.
function questions.craft(question)
	local item = createItem(question.text)
	if not item or not item.affixes or not item.base then
		return { error = "Not an item that can be crafted." }
	end
	local slot, with, now = getPlace(question)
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
			tried[index] = tried[index] or try(slot, question.text, function(changed) addModifier(changed, tiers[index].mod) end)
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

local function getEmptySockets(item)
	local empty = { }
	for index = 1, item.itemSocketCount or 0 do
		local name = item.runes[index]
		if not name or name == "None" then
			table.insert(empty, index)
		end
	end
	-- Something is in there that the program doesn't know.
	return #item.runeModLines > 0 and #empty == (item.itemSocketCount or 0) and { } or empty
end

-- A list of names as a check. Without a list everything is allowed.
local function createFilter(names)
	if not names then
		return function() return true end
	end
	local known = { }
	for _, name in ipairs(names) do
		known[name:lower()] = true
	end
	return function(name) return known[name:lower()] == true end
end

-- What one rune or soul core does in each worn item that has an empty socket.
function questions.sockets(question)
	if not hasCharacter then
		return { error = "There is no character." }
	end
	local isAllowed = createFilter(question.names)
	local places = { }
	for _, slot in ipairs(build.itemsTab.orderedSlots) do
		local worn = isCompared(slot) and build.itemsTab.items[slot.selItemId]
		local empty = worn and getEmptySockets(worn) or { }
		if #empty > 0 then
			local text = worn:BuildRaw()
			local runes = { }
			for _, rune in ipairs(build.itemsTab:GetValidRunesForItem(worn)) do
				if rune.name and rune.name ~= "None" and not rune.isSocketBound and isAllowed(rune.name) then
					local numbers = try(slot, text, function(changed)
						changed.runes[empty[1]] = rune.name
						changed:UpdateRunes()
					end)
					if numbers then
						table.insert(runes, { name = rune.name, text = rune.label, count = rune.limit == 1 and 1 or #empty, numbers = numbers })
					end
				end
			end
			table.insert(places, { slot = slot.slotName, empty = #empty, numbers = try(slot, text), runes = setmetatable(runes, { __jsontype = "array" }) })
		end
	end
	return { places = setmetatable(places, { __jsontype = "array" }) }
end

-- What the worn amulet would do with each notable that can be anointed and isn't taken yet.
function questions.anoints(question)
	local slot = build.itemsTab.slots["Amulet"]
	local worn = hasCharacter and slot and build.itemsTab.items[slot.selItemId]
	if not worn then
		return { error = "There is no amulet." }
	end
	local text = worn:BuildRaw()
	local isAllowed = createFilter(question.names)
	local anoints, current = { }, nil
	for _, line in ipairs(worn.enchantModLines) do
		current = line.line:match("^Allocates (.+)$") or current
	end
	for _, node in pairs(build.spec.nodes) do
		if node.type == "Notable" and node.recipe and #node.recipe > 0 and not node.ascendancyName and not node.alloc and isAllowed(node.dn) then
			local numbers
			if not question.onlyNames then
				numbers = try(slot, text, function(changed)
					changed.enchantModLines = { { enchant = true, line = "Allocates " .. node.dn } }
				end)
			end
			table.insert(anoints, {
				name = node.dn,
				text = table.concat(node.sd or { }, "\n"),
				needs = setmetatable(copyTable(node.recipe, true), { __jsontype = "array" }),
				numbers = numbers,
			})
		end
	end
	local without = not question.onlyNames and try(slot, text, function(changed) changed.enchantModLines = { } end) or nil
	return { current = current, numbers = without, anoints = setmetatable(anoints, { __jsontype = "array" }) }
end

-- What the character would have with uniques instead of what is worn, with usual rolls.
function questions.uniques(question)
	if not hasCharacter then
		return { error = "There is no character." }
	end
	local itemsTab = build.itemsTab
	local isAllowed = createFilter(question.names)
	local results = { }
	for _, list in pairs(data.uniques) do
		for _, raw in pairs(type(list) == "table" and list or { }) do
			local name = type(raw) == "string" and raw:match("^%s*([^\n]+)")
			if name and isAllowed(name) then
				local isFine, item = pcall(function() return new("Item"):Item(raw, "UNIQUE", true) end)
				if isFine and item and item.base and ((item.requirements and item.requirements.level) or 0) <= build.characterLevel then
					local lines = { }
					for _, kind in ipairs({ item.implicitModLines, item.explicitModLines }) do
						for _, modLine in ipairs(kind) do
							if not item.CheckModLineVariant or item:CheckModLineVariant(modLine) then
								table.insert(lines, modLine.line)
							end
						end
					end
					for _, slotName in ipairs(question.slots) do
						local slot = itemsTab.slots[slotName]
						if slot and (slot.weaponSet or slot:IsShown()) and itemsTab:IsItemValidForSlot(item, slotName) then
							item:NormaliseQuality()
							item:BuildModList()
							local isFitting, offHand = true, nil
							if slotName:match("^Weapon 1") then
								isFitting, offHand = fitsMainHand(slot, item)
							end
							local kept = offHand and offHand.selItemId
							if not isFitting then
								offHand.selItemId = 0
							end
							local numbers = tryEvaluate({ repSlotName = slotName, repItem = item })
							if not isFitting then
								offHand.selItemId = kept
							end
							if numbers then
								table.insert(results, { slot = slotName, name = name, base = item.baseName, lines = setmetatable(copyTable(lines, true), { __jsontype = "array" }), numbers = numbers })
							end
						end
					end
				end
			end
		end
	end
	return { uniques = setmetatable(results, { __jsontype = "array" }) }
end

-- What fills the empty sockets of an item the best.
function questions.runes(question)
	local item = createItem(question.text)
	if not item then
		return { error = "Not an item." }
	end
	local empty = getEmptySockets(item)
	local slot, with, now = getPlace(question)
	local runes = { }
	if #empty > 0 then
		for _, rune in ipairs(build.itemsTab:GetValidRunesForItem(item)) do
			if rune.name and rune.name ~= "None" and not rune.isSocketBound then
				local count = rune.limit == 1 and 1 or #empty
				local numbers = try(slot, question.text, function(changed)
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
	local slot, with, now = findSlot(question.text)
	local found = findModifiers(item)
	local essences = { }
	for _, essence in pairs(data.essences) do
		local id = essence.mods and (essence.mods[item.base.type] or essence.mods[(item.base.type:gsub(" ", ""))])
		local mod = id and (item.affixes[id] or data.itemMods.Exclusive[id])
		if mod and not found.groups[mod.group] and not essence.name:match("^Perfect") and (found[mod.type] or 0) < 3 then
			table.insert(essences, {
				name = essence.name,
				text = table.concat(getModLines(mod), ", "),
				numbers = try(slot, question.text, function(changed)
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
