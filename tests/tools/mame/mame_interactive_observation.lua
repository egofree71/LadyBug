-- Interactive observation variant of the existing user-provided
-- ladybug_sequence_trace.lua. v0.1
-- All existing game-observation readers are preserved unchanged.
-- K starts/stops a session. No automatic save-state load or emulator exit.
-- Each session produces a uniquely named JSONL file in the working directory.
-- Records: start (existing snapshot, including tick 0), frame, end.
-- Video frame boundaries are observations; this does not infer game logic ticks.
--
-- Configuration and recording options. Keep raw observations independent
-- of the eventual regression-fixture format.
local CONFIG = {
    output_prefix = "observation_interactive",
    output_dir = ".",

    key_token = "KEYCODE_K",
    key_label = "K",

    -- For Windows/debugging: keep files readable while MAME is still running.
    flush_every_trace_line = true,

    -- Usually keep this false. Initial snapshot already includes full VRAM/RAM.
    include_full_memory_each_frame = false,

    -- Useful for comparing enemy logic. This is only 0xB0 bytes per frame.
    include_logical_maze_each_frame = true,

    -- Diagnostics for reconstructing EnemyWork.preferred[].
    -- This polling mode is deliberately safe: it does not install memory taps
    -- and therefore keeps the proven save-state/post-load flow unchanged.
    include_preferred_change_events = true,

    door_vram_table = 0x0D1D,
    door_nav_index_table = 0x46C4,
    door_count = 20,

    vram_gate_base = 0xD080,
    vram_column_stride = 0x20,

    tile_horizontal = 0x36,
    tile_vertical = 0x3E,
}


-- Godot gate definitions copied from scenes/level/Level.tscn.
-- These ids are your Godot GateId values, not the arcade door-table order.
local GATES = {
    { id =  0, x =  2, y =  1, initial = "Horizontal" },
    { id =  1, x =  9, y =  1, initial = "Horizontal" },
    { id =  2, x =  4, y =  2, initial = "Horizontal" },
    { id =  3, x =  7, y =  2, initial = "Horizontal" },
    { id =  4, x =  1, y =  3, initial = "Vertical"   },
    { id =  5, x =  3, y =  3, initial = "Horizontal" },
    { id =  6, x =  8, y =  3, initial = "Horizontal" },
    { id =  7, x = 10, y =  3, initial = "Vertical"   },
    { id =  8, x =  4, y =  4, initial = "Horizontal" },
    { id =  9, x =  7, y =  4, initial = "Horizontal" },
    { id = 10, x =  3, y =  6, initial = "Vertical"   },
    { id = 11, x =  8, y =  6, initial = "Vertical"   },
    { id = 12, x =  2, y =  7, initial = "Vertical"   },
    { id = 13, x =  4, y =  7, initial = "Vertical"   },
    { id = 14, x =  7, y =  7, initial = "Vertical"   },
    { id = 15, x =  9, y =  7, initial = "Vertical"   },
    { id = 16, x =  4, y =  9, initial = "Horizontal" },
    { id = 17, x =  7, y =  9, initial = "Horizontal" },
    { id = 18, x =  2, y = 10, initial = "Horizontal" },
    { id = 19, x =  9, y = 10, initial = "Horizontal" },
}

-- Build a consistent key for a pivot when looking up an existing gate ID.
local function pivot_key(x, y)
    return string.format("%d,%d", math.floor(x), math.floor(y))
end

-- Index the existing scene definitions once, rather than scanning them for each observation.
local GATES_BY_PIVOT = {}
for _, g in ipairs(GATES) do
    GATES_BY_PIVOT[pivot_key(g.x, g.y)] = g
end

-- Shared emulator handles and per-session recording state.
local cpu = nil
local mem = nil
local trace_file = nil
local session_path = nil
local sequence_number = 0
local trace_lines_written = 0
local mame_frame = 0
local last_frame = nil
local capture_origin = "interactive"

-- Previous and current diagnostic observations; cleared at each recording start.
local previous_preferred_snapshot = nil
local current_preferred_change_events = {}
local preferred_change_events_total = 0

-- JSON serialization helpers: retain fixed-width hexadecimal strings for raw values.
local function h2(v) return string.format("%02X", v & 0xff) end
local function h4(v) return string.format("%04X", v & 0xffff) end
local function boolstr(v) return v and "true" or "false" end

-- Escape string content before adding JSON quotation marks.
local function escape_json(s)
    s = tostring(s or "")
    s = s:gsub('\\', '\\\\')
         :gsub('"', '\\"')
         :gsub('\b', '\\b')
         :gsub('\f', '\\f')
         :gsub('\n', '\\n')
         :gsub('\r', '\\r')
         :gsub('\t', '\\t')
    return s
end

-- Compose JSON strings, arrays and objects without an external library.
local function q(s) return '"' .. escape_json(s) .. '"' end
local function arr(items) return "[" .. table.concat(items, ",") .. "]" end
local function obj(items) return "{" .. table.concat(items, ",") .. "}" end

-- Report recorder errors without relying on the on-screen overlay.
local function log_error(message)
    if emu ~= nil and emu.print_error ~= nil then
        pcall(function() emu.print_error(message) end)
    else
        print(message)
    end
end

-- Read-only access helpers. Multi-byte values are read in little-endian order.
local function read_u8(addr) return mem:read_u8(addr) & 0xff end
local function read_u16_le(addr) return read_u8(addr) + (read_u8(addr + 1) << 8) end

-- Serialize a contiguous memory range as a compact hexadecimal string.
local function read_range_hex(start_addr, length)
    local out = {}
    for i = 0, length - 1 do
        out[#out + 1] = h2(read_u8(start_addr + i))
    end
    return table.concat(out, "")
end

-- Resolve fresh emulator handles at the beginning of each recording.
local function get_program_space()
    cpu = manager.machine.devices[":maincpu"]
    if cpu == nil then error("Cannot find device :maincpu") end
    mem = cpu.spaces["program"]
    if mem == nil then error("Cannot find :maincpu program address space") end
end

-- Try the known register aliases; unavailable diagnostic values remain absent.
local function state_value(names)
    if cpu == nil or cpu.state == nil then return nil end
    for _, name in ipairs(names) do
        local item = cpu.state[name]
        if item ~= nil then return item.value end
    end
    return nil
end

-- Format available CPU diagnostics without inventing a value for a missing register.
local function state_hex(names, digits)
    local v = state_value(names)
    if v == nil then return "" end
    if digits == 2 then return h2(v) end
    return h4(v)
end

-- Join the configured directory and filename prefix, including Windows separators.
local function output_path(suffix)
    local dir = CONFIG.output_dir or "."
    if dir == "" or dir == "." then
        return CONFIG.output_prefix .. suffix
    end
    local last = dir:sub(-1)
    if last == "/" or last == "\\" then
        return dir .. CONFIG.output_prefix .. suffix
    end
    return dir .. "/" .. CONFIG.output_prefix .. suffix
end

-- Fail explicitly if the destination file cannot be opened.
local function must_open(path, mode)
    local f, err = io.open(path, mode)
    if f == nil then error("Cannot open output file: " .. tostring(path) .. " / " .. tostring(err)) end
    return f
end

-- Classify an observed gate tile using the existing mapping.
-- Uncertain or transitional observations remain unknown rather than being guessed.
local function classify_gate_tile(tile)
    if tile == CONFIG.tile_horizontal then return "Horizontal", "BlocksVertical", "Stable", "Exact" end
    if tile == CONFIG.tile_vertical   then return "Vertical",   "BlocksHorizontal", "Stable", "Exact" end
    if tile == 0x3F then return "Unknown", "Unknown", "TransitionOrLocalDoorCandidate", "DiagnosticOnly" end
    if tile == 0x49 then return "Unknown", "Unknown", "ForcedReversalTileCandidate", "DiagnosticOnly" end
    return "Unknown", "Unknown", "Unknown", "None"
end

-- Convert the observed address into the existing tile coordinate representation.
local function arcade_addr_to_tile_xy(vram_addr)
    local off = vram_addr - CONFIG.vram_gate_base
    local column = math.floor(off / CONFIG.vram_column_stride)
    local row_from_bottom = off % CONFIG.vram_column_stride
    return column, row_from_bottom
end

-- Translate the recorded tile coordinates to a pivot in the project's coordinate system.
local function arcade_addr_to_godot_pivot(vram_addr)
    local column, row_from_bottom = arcade_addr_to_tile_xy(vram_addr)
    local x_num = column - 1
    local y_num = 27 - row_from_bottom
    local integer_pivot = (x_num % 2 == 0) and (y_num % 2 == 0)
    local x = math.floor(x_num / 2)
    local y = math.floor(y_num / 2)
    return x, y, column, row_from_bottom, integer_pivot
end

-- Preserve raw navigation diagnostics along with their existing decoded fields.
local function nav_cell_json(addr)
    local v = read_u8(addr)
    return obj({
        q("address") .. ":" .. q(h4(addr)),
        q("value") .. ":" .. q(h2(v)),
        q("allowedHighNibble") .. ":" .. q(h2((v >> 4) & 0x0f)),
        q("bfsLowNibble") .. ":" .. q(h2(v & 0x0f))
    })
end

-- Collect the optional local navigation diagnostic for the initial snapshot.
local function door_nav_probe_json(nav_addr)
    local addrs = { nav_addr, nav_addr - 1, nav_addr - 0x10, nav_addr - 0x0f }
    local out = {}
    for _, a in ipairs(addrs) do
        if a >= 0x6200 and a <= 0x62AF then out[#out + 1] = nav_cell_json(a) end
    end
    return arr(out)
end

-- Assemble one observed gate record, keeping the raw values and mapping result together.
local function arcade_entry(i)
    local vram_addr = read_u16_le(CONFIG.door_vram_table + i * 2)
    local tile = read_u8(vram_addr)
    local color = read_u8(vram_addr + 0x400)
    local orientation, logical_state, visual_state, confidence = classify_gate_tile(tile)
    local pivot_x, pivot_y, column, row_from_bottom, integer_pivot = arcade_addr_to_godot_pivot(vram_addr)
    local gate = nil
    if integer_pivot then gate = GATES_BY_PIVOT[pivot_key(pivot_x, pivot_y)] end
    local nav_index = read_u8(CONFIG.door_nav_index_table + i)
    local nav_addr = 0x6200 + nav_index

    return {
        arcade_index = i,
        gate = gate,
        pivot_x = pivot_x,
        pivot_y = pivot_y,
        column = column,
        row_from_bottom = row_from_bottom,
        integer_pivot = integer_pivot,
        vram_addr = vram_addr,
        tile = tile,
        color = color,
        orientation = orientation,
        logical_state = logical_state,
        visual_state = visual_state,
        confidence = confidence,
        nav_index = nav_index,
        nav_addr = nav_addr,
    }
end

-- Keep gate output ordering consistent across observations.
-- Unmatched observations are retained rather than silently discarded.
local function build_entries_sorted_by_godot_id()
    local entries = {}
    for i = 0, CONFIG.door_count - 1 do entries[#entries + 1] = arcade_entry(i) end
    table.sort(entries, function(a, b)
        local aid = a.gate and a.gate.id or 999
        local bid = b.gate and b.gate.id or 999
        if aid == bid then return a.arcade_index < b.arcade_index end
        return aid < bid
    end)
    return entries
end

-- Serialize one gate observation, including confidence and raw diagnostic fields.
local function gate_short_json(e)
    local gate = e.gate
    local id = gate and gate.id or -1
    local initial = gate and gate.initial or "Unknown"
    return obj({
        q("id") .. ":" .. tostring(id),
        q("godotGateId") .. ":" .. tostring(id),
        q("arcadeDoorTableIndex") .. ":" .. tostring(e.arcade_index),
        q("pivot") .. ":" .. obj({ q("x") .. ":" .. tostring(e.pivot_x), q("y") .. ":" .. tostring(e.pivot_y) }),
        q("initialOrientation") .. ":" .. q(initial),
        q("currentOrientation") .. ":" .. q(e.orientation),
        q("logicalState") .. ":" .. q(e.logical_state),
        q("visualState") .. ":" .. q(e.visual_state),
        q("tile") .. ":" .. q(h2(e.tile)),
        q("color") .. ":" .. q(h2(e.color)),
        q("vramAddress") .. ":" .. q(h4(e.vram_addr)),
        q("navIndex") .. ":" .. q(h2(e.nav_index)),
        q("navBaseAddress") .. ":" .. q(h4(e.nav_addr)),
        q("orientationConfidence") .. ":" .. q(e.confidence)
    })
end

-- Serialize all observed gates; include the larger diagnostic probe only when requested.
local function gates_json(include_nav_probe)
    local entries = build_entries_sorted_by_godot_id()
    local out = {}
    for _, e in ipairs(entries) do
        if include_nav_probe then
            local short = gate_short_json(e)
            -- Inject a small nav probe by removing final brace. Kept simple to avoid a huge per-frame trace.
            short = short:sub(1, -2) .. "," .. q("affectedNavigationCells6200") .. ":" .. door_nav_probe_json(e.nav_addr) .. "}"
            out[#out + 1] = short
        else
            out[#out + 1] = gate_short_json(e)
        end
    end
    return arr(out)
end

-- Summarize stable and unknown visual observations for initial diagnostics.
local function count_stable_gate_tiles()
    local stable, horizontal, vertical, unknown = 0, 0, 0, 0
    for i = 0, CONFIG.door_count - 1 do
        local addr = read_u16_le(CONFIG.door_vram_table + i * 2)
        local tile = read_u8(addr)
        if tile == CONFIG.tile_horizontal then stable = stable + 1; horizontal = horizontal + 1
        elseif tile == CONFIG.tile_vertical then stable = stable + 1; vertical = vertical + 1
        else unknown = unknown + 1 end
    end
    return stable, horizontal, vertical, unknown
end

-- Check whether the existing gate mapping covers the expected project IDs.
local function mapping_diagnostics_json()
    local entries = build_entries_sorted_by_godot_id()
    local matched = 0
    local unmatched = 0
    local seen_ids = {}
    for _, e in ipairs(entries) do
        if e.gate ~= nil and e.integer_pivot then
            matched = matched + 1
            seen_ids[e.gate.id] = true
        else
            unmatched = unmatched + 1
        end
    end
    local missing = {}
    for _, g in ipairs(GATES) do
        if not seen_ids[g.id] then missing[#missing + 1] = tostring(g.id) end
    end
    return obj({
        q("matchedGodotGateCount") .. ":" .. tostring(matched),
        q("unmatchedArcadeDoorCount") .. ":" .. tostring(unmatched),
        q("missingGodotGateIds") .. ":" .. q(table.concat(missing, ","))
    })
end

-- Return a diagnostic heuristic only; this does not prevent starting a recording.
local function likely_gameplay_state()
    local stable = count_stable_gate_tiles()
    local px = read_u8(0x6027)
    local py = read_u8(0x6028)
    return (px >= 0x00 and px <= 0xB0 and py >= 0x00 and py <= 0xD0 and stable >= 10)
end

-- Serialize an existing enemy-slot observation, retaining raw and decoded values.
local function enemy_slot_json(slot, base)
    local raw = read_u8(base)
    local dir = (raw >> 4) & 0x0f
    local collision_active = (raw & 0x02) ~= 0
    local bit0 = (raw & 0x01) ~= 0
    return obj({
        q("slot") .. ":" .. tostring(slot),
        q("addr") .. ":" .. q(h4(base)),
        q("raw") .. ":" .. q(h2(raw)),
        q("dir") .. ":" .. q(h2(dir)),
        q("bit0") .. ":" .. boolstr(bit0),
        q("collisionActive") .. ":" .. boolstr(collision_active),
        q("x") .. ":" .. q(h2(read_u8(base + 1))),
        q("y") .. ":" .. q(h2(read_u8(base + 2))),
        q("sprite") .. ":" .. q(h2(read_u8(base + 3))),
        q("attr") .. ":" .. q(h2(read_u8(base + 4)))
    })
end

-- Record every slot, including inactive slots, so observed identities stay consistent.
-- The regression fixture can decide later which slots are relevant.
local function enemies_json()
    return arr({
        enemy_slot_json(0, 0x602b),
        enemy_slot_json(1, 0x6030),
        enemy_slot_json(2, 0x6035),
        enemy_slot_json(3, 0x603a)
    })
end

-- Collect the existing player observation fields for the current frame.
local function player_json()
    return obj({
        q("raw") .. ":" .. q(h2(read_u8(0x6026))),
        q("x") .. ":" .. q(h2(read_u8(0x6027))),
        q("y") .. ":" .. q(h2(read_u8(0x6028))),
        q("sprite") .. ":" .. q(h2(read_u8(0x6029))),
        q("attr") .. ":" .. q(h2(read_u8(0x602a))),
        q("turnTargetX") .. ":" .. q(h2(read_u8(0x6196))),
        q("turnTargetY") .. ":" .. q(h2(read_u8(0x6197))),
        q("currentDir") .. ":" .. q(h2(read_u8(0x6198)))
    })
end

-- Collect the existing movement-state diagnostics without modifying emulator memory.
local function enemy_work_json()
    return obj({
        q("tempDir") .. ":" .. q(h2(read_u8(0x61bd))),
        q("tempX") .. ":" .. q(h2(read_u8(0x61be))),
        q("tempY") .. ":" .. q(h2(read_u8(0x61bf))),
        q("rejectedMask") .. ":" .. q(h2(read_u8(0x61c1))),
        q("fallbackMask") .. ":" .. q(h2(read_u8(0x61c2))),
        q("preferred") .. ":" .. arr({
            q(h2(read_u8(0x61c4))), q(h2(read_u8(0x61c5))),
            q(h2(read_u8(0x61c6))), q(h2(read_u8(0x61c7)))
        }),
        q("chaseTimers") .. ":" .. arr({
            q(h2(read_u8(0x61ce))), q(h2(read_u8(0x61cf))),
            q(h2(read_u8(0x61d0))), q(h2(read_u8(0x61d1)))
        }),
        q("chaseRoundRobin") .. ":" .. q(h2(read_u8(0x61d2)))
    })
end

-- Record the existing timer diagnostics for the current observation.
local function timers_json()
    return obj({
        q("61B4") .. ":" .. q(h2(read_u8(0x61b4))),
        q("61B5") .. ":" .. q(h2(read_u8(0x61b5))),
        q("61B6") .. ":" .. q(h2(read_u8(0x61b6))),
        q("61B7") .. ":" .. q(h2(read_u8(0x61b7))),
        q("61B8") .. ":" .. q(h2(read_u8(0x61b8))),
        q("61B9") .. ":" .. q(h2(read_u8(0x61b9))),
        q("freeze61E1") .. ":" .. q(h2(read_u8(0x61e1))),
        q("collectibleColorCounter6199") .. ":" .. q(h4(read_u8(0x6199) + (read_u8(0x619a) << 8)))
    })
end

-- Record the existing input and configuration port diagnostics.
local function ports_json()
    return obj({
        q("in0_9000") .. ":" .. q(h2(read_u8(0x9000))),
        q("in1_9001") .. ":" .. q(h2(read_u8(0x9001))),
        q("dsw0_9002") .. ":" .. q(h2(read_u8(0x9002))),
        q("dsw1_9003") .. ":" .. q(h2(read_u8(0x9003)))
    })
end

-- Read the diagnostic values tracked by the existing per-frame comparison.
local function preferred_snapshot_values()
    return {
        read_u8(0x61c4),
        read_u8(0x61c5),
        read_u8(0x61c6),
        read_u8(0x61c7)
    }
end

-- Serialize the diagnostic snapshot in its existing slot order.
local function preferred_snapshot_json(values)
    return arr({
        q(h2(values[1] or 0)),
        q(h2(values[2] or 0)),
        q(h2(values[3] or 0)),
        q(h2(values[4] or 0))
    })
end

-- Serialize one observed difference and its associated frame diagnostics.
local function preferred_change_event_json(e)
    return obj({
        q("tick") .. ":" .. tostring(e.tick or 0),
        q("mameFrame") .. ":" .. tostring(e.mame_frame or 0),
        q("pc") .. ":" .. q(e.pc or ""),
        q("r") .. ":" .. q(e.r or ""),
        q("addr") .. ":" .. q(h4(e.addr or 0)),
        q("slot") .. ":" .. tostring(e.slot or 0),
        q("old") .. ":" .. q(h2(e.old or 0)),
        q("new") .. ":" .. q(h2(e.new or 0)),
        q("preferredBefore") .. ":" .. preferred_snapshot_json(e.preferred_before or {0, 0, 0, 0}),
        q("preferredAfter") .. ":" .. preferred_snapshot_json(e.preferred_after or {0, 0, 0, 0})
    })
end

-- Serialize only the differences detected at the current observation boundary.
local function preferred_change_events_json()
    local out = {}
    for _, e in ipairs(current_preferred_change_events) do
        out[#out + 1] = preferred_change_event_json(e)
    end
    return arr(out)
end

-- Compare consecutive observations of the tracked diagnostic values.
-- This is polling, not an instruction-level event trace: intermediate changes
-- within a frame may be missed, and the sampled CPU context is not the write context.
local function update_preferred_change_events(tick)
    current_preferred_change_events = {}

    if not CONFIG.include_preferred_change_events then
        previous_preferred_snapshot = preferred_snapshot_values()
        return
    end

    local current = preferred_snapshot_values()

    if previous_preferred_snapshot == nil then
        previous_preferred_snapshot = current
        return
    end

    for i = 1, 4 do
        local old_value = previous_preferred_snapshot[i] or 0
        local new_value = current[i] or 0

        if old_value ~= new_value then
            current_preferred_change_events[#current_preferred_change_events + 1] = {
                tick = tick,
                mame_frame = mame_frame,
                pc = state_hex({"CURPC", "PC", "rPC"}, 4),
                r = state_hex({"R", "rR", "IR"}, 2),
                addr = 0x61c3 + i,
                slot = i - 1,
                old = old_value,
                new = new_value,
                preferred_before = previous_preferred_snapshot,
                preferred_after = current
            }
            preferred_change_events_total = preferred_change_events_total + 1
        end
    end

    previous_preferred_snapshot = current
end

-- Build one observation using the existing trace schema.
-- The tick is a recording-relative sample index, not a verified game-logic tick.
-- Include optional raw memory diagnostics according to the capture configuration.
local function frame_json(tick, phase)
    local fields = {
        q("schema") .. ":" .. q("ladybug.sequenceTrace.v7"),
        q("tick") .. ":" .. tostring(tick),
        q("phase") .. ":" .. q(phase),
        q("mameFrame") .. ":" .. tostring(mame_frame),
        q("pc") .. ":" .. q(state_hex({"CURPC", "PC", "rPC"}, 4)),
        q("r") .. ":" .. q(state_hex({"R", "rR", "IR"}, 2)),
        q("player") .. ":" .. player_json(),
        q("enemies") .. ":" .. enemies_json(),
        q("gates") .. ":" .. gates_json(false),
        q("enemyWork") .. ":" .. enemy_work_json(),
        q("preferredChangeEvents") .. ":" .. preferred_change_events_json(),
        q("timers") .. ":" .. timers_json(),
        q("ports") .. ":" .. ports_json()
    }

    if CONFIG.include_logical_maze_each_frame then
        fields[#fields + 1] = q("logicalMaze6200_62AF") .. ":" .. q(read_range_hex(0x6200, 0x00b0))
    end

    if CONFIG.include_full_memory_each_frame then
        fields[#fields + 1] = q("ram6000_62AF") .. ":" .. q(read_range_hex(0x6000, 0x02b0))
        fields[#fields + 1] = q("vramD000_D3FF") .. ":" .. q(read_range_hex(0xd000, 0x0400))
        fields[#fields + 1] = q("colorD400_D7FF") .. ":" .. q(read_range_hex(0xd400, 0x0400))
    end

    return obj(fields)
end

-- Build a self-contained initial observation, including metadata and diagnostics.
-- Keep this richer than ordinary frame records so later analysis has context.
local function snapshot_json()
    local stable, horizontal, vertical, unknown = count_stable_gate_tiles()
    return obj({
        q("schema") .. ":" .. q("ladybug.sequenceInitialSnapshot.v7"),
        q("game") .. ":" .. q(emu.romname()),
        q("system") .. ":" .. q(emu.gamename()),
        q("mameVersion") .. ":" .. q(emu.app_name() .. " " .. emu.app_version()),
        q("captureOrigin") .. ":" .. q(capture_origin),
        q("tick0Meaning") .. ":" .. q("State observed on the frame boundary when recording starts"),
        q("looksLikeGameplay") .. ":" .. boolstr(likely_gameplay_state()),
        q("preferredChangeEvents") .. ":" .. q("safe per-frame polling diff for 0x61C4..0x61C7; not exact write PC"),
        q("stableGateTileCount") .. ":" .. tostring(stable),
        q("horizontalTile36Count") .. ":" .. tostring(horizontal),
        q("verticalTile3ECount") .. ":" .. tostring(vertical),
        q("unknownDoorTileCount") .. ":" .. tostring(unknown),
        q("mappingDiagnostics") .. ":" .. mapping_diagnostics_json(),
        q("gateMapping") .. ":" .. obj({
            q("source") .. ":" .. q("Arcade ROM table 0x0D1D for VRAM tile address, 0x46C4 for navigation-map index"),
            q("vramLayout") .. ":" .. q("D080..D3FF column-major, bottom-to-top"),
            q("pivotFormula") .. ":" .. q("column=floor((addr-D080)/0x20); row=(addr-D080)%0x20; GatePivot.x=floor((column-1)/2); GatePivot.y=floor((27-row)/2)"),
            q("stableTile36") .. ":" .. q("Horizontal"),
            q("stableTile3E") .. ":" .. q("Vertical")
        }),
        q("gates") .. ":" .. gates_json(true),
        q("player") .. ":" .. player_json(),
        q("enemies") .. ":" .. enemies_json(),
        q("enemyWork") .. ":" .. enemy_work_json(),
        q("timers") .. ":" .. timers_json(),
        q("ports") .. ":" .. ports_json(),
        q("ram6000_62AF") .. ":" .. q(read_range_hex(0x6000, 0x02b0)),
        q("logicalMaze6200_62AF") .. ":" .. q(read_range_hex(0x6200, 0x00b0)),
        q("vramD000_D3FF") .. ":" .. q(read_range_hex(0xd000, 0x0400)),
        q("colorD400_D7FF") .. ":" .. q(read_range_hex(0xd400, 0x0400)),
        q("tick0") .. ":" .. frame_json(0, "interactive_tick0")
    })
end

-- Generic recording lifecycle; the observation readers above are supplied
-- by the original project. No game memory is written by this lifecycle.
-- Set up the input and screen interfaces used by the interactive recorder.
local machine = manager.machine
local input = machine.input
local key = input:code_from_token(CONFIG.key_token)
local screen
for _, candidate in pairs(machine.screens) do
    screen = candidate
    break
end
assert(screen ~= nil, "No emulator video screen")

-- Track key state to detect presses rather than repeatedly toggling while a key is held.
local key_was_down = input:code_pressed(key)
local subscriptions = {}
-- The notifier subscriptions must remain alive.
MAME_INTERACTIVE_OBSERVATION_SUBSCRIPTIONS = subscriptions

-- Read the emulator video-frame counter; MAME versions may expose it
-- as a numeric property or as a method.
local function getscreenframe()
    local value = screen.frame_number
    if type(value) == "function" then value = screen:frame_number() end
    if type(value) ~= "number" then
        error("Unsupported screen.frame_number API")
    end
    return value
end

-- Report the current recording status in the console and, when available, on screen.
local function notify(message)
    print("[Observation] " .. message)
    pcall(function() machine:popmessage(message) end)
end

-- Write exactly one JSON object per line (JSON Lines / JSONL).
local function emit(line)
    local ok, err = trace_file:write(line, "\n")
    if not ok then error("Write failed: " .. tostring(err)) end
end

-- Flush buffered output and surface write errors.
local function flush()
    local ok, err = trace_file:flush()
    if not ok then error("Flush failed: " .. tostring(err)) end
end

-- Choose a new session filename; never intentionally overwrite a previous recording.
local function unique_output_path()
    local timestamp = os.date("%Y%m%d_%H%M%S")
    while true do
        sequence_number = sequence_number + 1
        local path = output_path(string.format("_%s_%03d.jsonl", timestamp, sequence_number))
        local existing = io.open(path, "rb")
        if existing == nil then return path end
        existing:close()
    end
end

-- Close the stream after an error without claiming a complete recording.
-- A partially written file may remain and must be treated as incomplete.
local function abort_capture(err)
    if trace_file ~= nil then
        pcall(function() trace_file:close() end)
        trace_file = nil
    end
    log_error("[Observation] Recording failed; any output is incomplete: " .. tostring(err))
    notify("Recording error; check console")
end

-- Finish a live session with an explicit end record, flush and close the stream.
-- The sample count includes the initial observation; the reason describes why it stopped.
local function finish_capture(reason)
    if trace_file == nil then return end
    local ok, err = pcall(function()
        emit(obj({
            q("type") .. ":" .. q("end"),
            q("samples") .. ":" .. tostring(trace_lines_written),
            q("reason") .. ":" .. q(reason),
            q("preferredChangeEventsTotal") .. ":" .. tostring(preferred_change_events_total)
        }))
        flush()
        local closed, close_error = trace_file:close()
        trace_file = nil
        if not closed then error("Close failed: " .. tostring(close_error)) end
    end)
    if not ok then
        abort_capture(err)
        return
    end
    notify("Saved " .. session_path .. " (" .. trace_lines_written .. " observations)")
end

-- Open a fresh session and write the start record with its initial observation.
-- No save state is automatically loaded and the emulator continues running.
local function start_capture(frame)
    if trace_file ~= nil then return end
    get_program_space()

    -- Each recording is independent. Do not carry diagnostic polling history
    -- or counters across sessions.
    previous_preferred_snapshot = nil
    current_preferred_change_events = {}
    preferred_change_events_total = 0
    trace_lines_written = 0
    last_frame = frame
    mame_frame = frame

    session_path = unique_output_path()
    trace_file = must_open(session_path, "wb")
    update_preferred_change_events(0)
    emit(obj({
        q("type") .. ":" .. q("start"),
        q("schema") .. ":" .. q("mame-interactive-observation-v1"),
        q("utc") .. ":" .. q(os.date("!%Y-%m-%dT%H:%M:%SZ")),
        q("initial") .. ":" .. snapshot_json()
    }))
    trace_lines_written = 1 -- initial observation includes the existing tick 0
    flush()
    notify("Recording started: " .. session_path)
end

-- Poll the recording key, toggle on a new press, and otherwise record at most
-- one observation for each consecutive video frame.
local function on_frame()
    local down = input:code_pressed(key)
    local toggled = down and not key_was_down
    key_was_down = down
    if toggled then
        if trace_file ~= nil then
            finish_capture("key")
        else
            start_capture(getscreenframe())
        end
        return
    end
    if trace_file == nil then return end

    -- Ignore duplicate notifications and stop if the frame counter stops being consecutive.
    local frame = getscreenframe()
    if frame == last_frame then return end
    if frame < last_frame then
        finish_capture("frame_counter_reset")
        return
    end
    if frame ~= last_frame + 1 then
        -- Preserve the valid prefix instead of silently hiding skipped frames.
        finish_capture("frame_gap")
        return
    end
    mame_frame = frame
    -- The initial observation is sample zero; subsequent samples use consecutive indexes.
    local tick = trace_lines_written
    update_preferred_change_events(tick)
    emit(obj({
        q("type") .. ":" .. q("frame"),
        q("data") .. ":" .. frame_json(tick, "frame_done")
    }))
    trace_lines_written = trace_lines_written + 1
    last_frame = frame
    if CONFIG.flush_every_trace_line or trace_lines_written % 60 == 0 then flush() end
end

-- Contain callback failures so that recording errors close the current file.
local function safe_frame()
    local ok, err = pcall(on_frame)
    if not ok then abort_capture(err) end
end

-- Display the recording indicator only while a session is open.
local function draw_overlay()
    if trace_file ~= nil then
        screen:draw_text("left", 3,
            "REC " .. trace_lines_written .. " [" .. CONFIG.key_label .. "]",
            0xffff5555, 0xcc000000)
    end
end

-- Prefer the machine-frame notification for observation and use frame-done for drawing.
-- Fall back to the older frame-done callback when the notifier is unavailable.
if emu.add_machine_frame_notifier ~= nil then
    subscriptions[#subscriptions + 1] = emu.add_machine_frame_notifier(safe_frame)
    emu.register_frame_done(draw_overlay, "frame")
else
    emu.register_frame_done(function()
        safe_frame()
        draw_overlay()
    end, "frame")
end

-- Close an active session when the emulator stops, using the available callback API.
if emu.add_machine_stop_notifier ~= nil then
    subscriptions[#subscriptions + 1] = emu.add_machine_stop_notifier(function()
        finish_capture("stop")
    end)
elseif emu.register_stop ~= nil then
    emu.register_stop(function() finish_capture("stop") end)
end
-- Do not continue a recording across an emulator reset.
if emu.add_machine_reset_notifier ~= nil then
    subscriptions[#subscriptions + 1] = emu.add_machine_reset_notifier(function()
        finish_capture("reset")
    end)
end
-- Likewise, finish a session if a save state is loaded.
if emu.add_machine_post_load_notifier ~= nil then
    subscriptions[#subscriptions + 1] = emu.add_machine_post_load_notifier(function()
        finish_capture("state_load")
    end)
end

notify("Ready. Press " .. CONFIG.key_label .. " to start/stop.")
