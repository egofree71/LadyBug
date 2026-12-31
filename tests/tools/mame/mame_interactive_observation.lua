-- Records Lady Bug gameplay observations under MAME, for the C# replay tests.
-- K starts/stops a session. No automatic save-state load or emulator exit.
-- Each session produces a uniquely named JSONL file in the working directory.
-- No game memory is written.
--
-- Format, one JSON object per line, memory bytes as hexadecimal strings:
--   start  what does not change: gates, DIP switches, and a memory dump for later analysis
--   frame  one line per video frame, from tick 0
--   end    number of frames and reason
-- Values are raw. Anything that can be derived from them is left to the reader.
local CONFIG = {
    output_prefix = "observation_interactive",
    output_dir = ".",

    key_token = "KEYCODE_K",
    key_label = "K",

    -- Keep files readable while MAME is still running.
    flush_every_trace_line = true,

    -- ROM table of the VRAM addresses of the gate center tiles.
    door_vram_table = 0x0D1D,
    door_count = 20,

    vram_gate_base = 0xD080,
    vram_column_stride = 0x20,
}

-- Gate pivots copied from scenes/level/Level.tscn, in GateId order from 0.
-- The arcade door table uses another order.
local GATE_PIVOTS = {
    { 2, 1 }, { 9, 1 }, { 4, 2 }, { 7, 2 }, { 1, 3 }, { 3, 3 }, { 8, 3 }, { 10, 3 },
    { 4, 4 }, { 7, 4 }, { 3, 6 }, { 8, 6 }, { 2, 7 }, { 4, 7 }, { 7, 7 }, { 9, 7 },
    { 4, 9 }, { 7, 9 }, { 2, 10 }, { 9, 10 },
}

-- Shared emulator handles and per-session recording state.
local cpu = nil
local mem = nil
local trace_file = nil
local session_path = nil
local sequence_number = 0
local trace_lines_written = 0
local last_frame = nil

-- Gates of the current session, in GateId order.
local gates = {}

-- JSON serialization helpers: retain fixed-width hexadecimal strings for raw values.
local function h2(v) return string.format("%02X", v & 0xff) end
local function h4(v) return string.format("%04X", v & 0xffff) end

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

-- Serialize consecutive bytes as a JSON array of hexadecimal strings.
local function byte_array(start_addr, length)
    local out = {}
    for i = 0, length - 1 do out[#out + 1] = q(h2(read_u8(start_addr + i))) end
    return arr(out)
end

-- Serialize named bytes: { { "name", address }, ... }.
local function bytes_json(fields)
    local out = {}
    for _, field in ipairs(fields) do
        out[#out + 1] = q(field[1]) .. ":" .. q(h2(read_u8(field[2])))
    end
    return out
end

-- Find the VRAM address of every gate. VRAM is column-major, bottom to top.
local function read_gates()
    local address_by_pivot = {}
    for i = 0, CONFIG.door_count - 1 do
        local addr = read_u16_le(CONFIG.door_vram_table + i * 2)
        local column = (addr - CONFIG.vram_gate_base) // CONFIG.vram_column_stride
        local row = (addr - CONFIG.vram_gate_base) % CONFIG.vram_column_stride
        address_by_pivot[string.format("%d,%d", (column - 1) // 2, (27 - row) // 2)] = addr
    end

    local result = {}
    for i, pivot in ipairs(GATE_PIVOTS) do
        local addr = address_by_pivot[string.format("%d,%d", pivot[1], pivot[2])]
        if addr == nil then error("Gate " .. (i - 1) .. " is not in the arcade door table") end
        result[i] = { id = i - 1, x = pivot[1], y = pivot[2], addr = addr }
    end
    return result
end

local function gates_json()
    local out = {}
    for i, g in ipairs(gates) do
        out[i] = obj({
            q("id") .. ":" .. g.id,
            q("x") .. ":" .. g.x,
            q("y") .. ":" .. g.y,
            q("vramAddress") .. ":" .. q(h4(g.addr))
        })
    end
    return arr(out)
end

-- Center tile of every gate, two digits each, in GateId order:
-- 36 horizontal, 3E vertical, 42 and 48 while turning.
local function gate_tiles_hex()
    local out = {}
    for i, g in ipairs(gates) do out[i] = h2(read_u8(g.addr)) end
    return table.concat(out)
end

-- The raw byte holds the direction (high nibble), the active bit (02) and the
-- waiting-in-the-lair bit (01). Every slot is recorded, including empty ones.
local function enemies_json()
    local out = {}
    for slot = 0, 3 do
        local base = 0x602b + slot * 5
        out[#out + 1] = obj(bytes_json({
            { "raw", base }, { "x", base + 1 }, { "y", base + 2 },
            { "sprite", base + 3 }, { "attr", base + 4 }
        }))
    end
    return arr(out)
end

local function player_json()
    return obj(bytes_json({
        { "raw", 0x6026 }, { "x", 0x6027 }, { "y", 0x6028 },
        { "sprite", 0x6029 }, { "attr", 0x602a },
        { "turnTargetX", 0x6196 }, { "turnTargetY", 0x6197 }, { "currentDir", 0x6198 }
    }))
end

local function enemy_work_json()
    local out = bytes_json({
        { "tempDir", 0x61bd }, { "tempX", 0x61be }, { "tempY", 0x61bf },
        { "rejectedMask", 0x61c1 }, { "fallbackMask", 0x61c2 },
        { "chaseRoundRobin", 0x61d2 }
    })
    out[#out + 1] = q("preferred") .. ":" .. byte_array(0x61c4, 4)
    out[#out + 1] = q("chaseTimers") .. ":" .. byte_array(0x61ce, 4)
    return obj(out)
end

local function timers_json()
    local out = bytes_json({
        { "61B4", 0x61b4 }, { "61B5", 0x61b5 }, { "61B6", 0x61b6 }, { "61B7", 0x61b7 },
        { "61B8", 0x61b8 }, { "61B9", 0x61b9 }, { "61E1", 0x61e1 }
    })
    out[#out + 1] = q("6199") .. ":" .. q(h4(read_u16_le(0x6199)))
    return obj(out)
end

local function start_json()
    return obj({
        q("type") .. ":" .. q("start"),
        q("schema") .. ":" .. q("mame-interactive-observation-v2"),
        q("utc") .. ":" .. q(os.date("!%Y-%m-%dT%H:%M:%SZ")),
        q("mameVersion") .. ":" .. q(emu.app_name() .. " " .. emu.app_version()),
        q("dsw") .. ":" .. byte_array(0x9002, 2),
        q("gates") .. ":" .. gates_json(),
        q("ram6000_62AF") .. ":" .. q(read_range_hex(0x6000, 0x02b0)),
        q("vramD000_D3FF") .. ":" .. q(read_range_hex(0xd000, 0x0400)),
        q("colorD400_D7FF") .. ":" .. q(read_range_hex(0xd400, 0x0400))
    })
end

-- One observation. The tick is a sample index, not a verified game-logic tick.
local function frame_json(tick, frame)
    return obj({
        q("type") .. ":" .. q("frame"),
        q("tick") .. ":" .. tick,
        q("mameFrame") .. ":" .. frame,
        q("pc") .. ":" .. q(state_hex({"CURPC", "PC", "rPC"}, 4)),
        q("r") .. ":" .. q(state_hex({"R", "rR", "IR"}, 2)),
        q("player") .. ":" .. player_json(),
        q("enemies") .. ":" .. enemies_json(),
        q("enemyWork") .. ":" .. enemy_work_json(),
        q("timers") .. ":" .. timers_json(),
        q("inputs") .. ":" .. byte_array(0x9000, 2),
        q("gates") .. ":" .. q(gate_tiles_hex()),
        q("maze6200_62AF") .. ":" .. q(read_range_hex(0x6200, 0x00b0))
    })
end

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
-- The reason describes why it stopped.
local function finish_capture(reason)
    if trace_file == nil then return end
    local ok, err = pcall(function()
        emit(obj({
            q("type") .. ":" .. q("end"),
            q("samples") .. ":" .. tostring(trace_lines_written),
            q("reason") .. ":" .. q(reason)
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

-- Write one observation of the current frame.
local function record_frame(frame)
    emit(frame_json(trace_lines_written, frame))
    trace_lines_written = trace_lines_written + 1
    last_frame = frame
    if CONFIG.flush_every_trace_line or trace_lines_written % 60 == 0 then flush() end
end

-- Open a fresh session and write the start record, then tick 0.
-- No save state is automatically loaded and the emulator continues running.
local function start_capture(frame)
    if trace_file ~= nil then return end
    get_program_space()
    gates = read_gates()
    trace_lines_written = 0

    session_path = unique_output_path()
    trace_file = must_open(session_path, "wb")
    emit(start_json())
    record_frame(frame)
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
    record_frame(frame)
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
