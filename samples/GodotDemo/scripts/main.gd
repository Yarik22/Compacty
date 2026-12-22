extends Node3D

const CLIENT_SCRIPT := preload("res://scripts/palletization_client.gd")

const MM := 0.001
const PALLET_GAP_MM := 250.0
const TYPE_COLORS := [
	Color(0.35, 0.62, 0.90),
	Color(0.92, 0.58, 0.24),
	Color(0.42, 0.78, 0.52),
	Color(0.86, 0.40, 0.45),
	Color(0.72, 0.55, 0.86),
	Color(0.95, 0.84, 0.35),
]
const OPTIMIZER_OPTIONS := [
	{"label": "Beam Search (4)", "spec": "beam:4"},
	{"label": "Beam Search (8)", "spec": "beam:8"},
	{"label": "Greedy + EP", "spec": "greedy"},
	{"label": "Layer-Based", "spec": "layer"},
]
const PRESET_OPTIONS := [
	{"label": "Смешанный (18)", "path": "res://data/sample_request.json"},
	{"label": "Однородные (48)", "path": "res://data/homogeneous.json"},
	{"label": "Ограниченные ориентации (90)", "path": "res://data/restricted.json"},
	{"label": "Вода (3)", "path": "res://data/water.json"},
	{"label": "Еда наверху (15)", "path": "res://data/food.json"},
	{"label": "Хрупкое (2)", "path": "res://data/fragile.json"},
]
const AUTO_SPEED_LABELS := ["1×", "2×", "4×"]
const AUTO_SPEED_INTERVALS := [1.0, 0.5, 0.25]

@onready var _client = CLIENT_SCRIPT.new()

var _camera: Camera3D
var _camera_pivot: Node3D
var _orbit_yaw := 0.7
var _orbit_pitch := 0.55
var _orbit_distance := 4.5
var _auto_rotate := true
var _dragging := false

var _root_3d: Node3D
var _panel: PanelContainer
var _status_scroll: ScrollContainer
var _status_label: RichTextLabel
var _preset_select: OptionButton
var _optimizer_select: OptionButton
var _chunk_select: OptionButton
var _prev_step_button: Button
var _next_step_button: Button
var _auto_step_button: Button
var _auto_speed_select: OptionButton
var _step_label: Label
var _solve_button: Button
var _cancel_button: Button
var _open_button: Button
var _save_button: Button
var _file_message: Label
var _open_dialog: FileDialog
var _save_dialog: FileDialog
var _active_preset_label := ""
var _picking_chunks: Array = []
var _current_chunk_index := 0
var _current_step_index := 0
var _item_nodes: Dictionary = {}
var _picking_controls_enabled := false
var _suppress_chunk_signal := false
var _auto_play := false
var _auto_timer := 0.0
var _custom_preset_index := -1
var _custom_request_text := ""
var _suppress_preset_signal := false

var _last_result: Dictionary = {}
var _last_error: String = ""

func _ready() -> void:
	add_child(_client)
	_client.solve_succeeded.connect(_on_solve_succeeded)
	_client.solve_failed.connect(_on_solve_failed)
	_build_scene()
	_build_ui()
	_run_solve()

func _build_scene() -> void:
	_root_3d = Node3D.new()
	_root_3d.name = "LayoutRoot"
	add_child(_root_3d)

	var env := WorldEnvironment.new()
	var environment := Environment.new()
	environment.background_mode = Environment.BG_COLOR
	environment.background_color = Color(0.13, 0.14, 0.16)
	environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	environment.ambient_light_color = Color(0.75, 0.78, 0.82)
	environment.ambient_light_energy = 0.7
	env.environment = environment
	add_child(env)

	var sun := DirectionalLight3D.new()
	sun.rotation_degrees = Vector3(-50, -35, 0)
	sun.light_energy = 1.4
	sun.shadow_enabled = true
	add_child(sun)

	var fill := DirectionalLight3D.new()
	fill.rotation_degrees = Vector3(-20, 145, 0)
	fill.light_energy = 0.35
	add_child(fill)

	_camera_pivot = Node3D.new()
	_camera_pivot.position = Vector3(0, 0.4, 0)
	add_child(_camera_pivot)
	_camera = Camera3D.new()
	_camera.current = true
	_camera_pivot.add_child(_camera)
	_update_camera()

	var floor_mesh := MeshInstance3D.new()
	var plane := PlaneMesh.new()
	plane.size = Vector2(20, 20)
	floor_mesh.mesh = plane
	var floor_mat := StandardMaterial3D.new()
	floor_mat.albedo_color = Color(0.20, 0.21, 0.23)
	floor_mat.roughness = 1.0
	floor_mesh.material_override = floor_mat
	floor_mesh.position = Vector3(0, -0.001, 0)
	add_child(floor_mesh)

func _build_ui() -> void:
	var canvas := CanvasLayer.new()
	add_child(canvas)

	_panel = PanelContainer.new()
	_panel.position = Vector2(16, 16)
	_panel.size = Vector2(560, 0)
	canvas.add_child(_panel)

	var vbox := VBoxContainer.new()
	_panel.add_child(vbox)

	_status_scroll = ScrollContainer.new()
	_status_scroll.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_status_scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_status_scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	_status_scroll.vertical_scroll_mode = ScrollContainer.SCROLL_MODE_AUTO
	_status_scroll.custom_minimum_size = Vector2(0, 96)
	vbox.add_child(_status_scroll)

	_status_label = RichTextLabel.new()
	_status_label.bbcode_enabled = true
	_status_label.fit_content = true
	_status_label.scroll_active = false
	_status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status_label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_status_label.text = "Запуск..."
	_status_scroll.add_child(_status_label)

	var preset_row := HFlowContainer.new()
	vbox.add_child(preset_row)

	var preset_label := Label.new()
	preset_label.text = "Набор:"
	preset_row.add_child(preset_label)

	_preset_select = OptionButton.new()
	for preset in PRESET_OPTIONS:
		_preset_select.add_item(str(preset["label"]))
	_preset_select.selected = 0
	_preset_select.item_selected.connect(_on_preset_selected)
	preset_row.add_child(_preset_select)

	var selector_row := HFlowContainer.new()
	vbox.add_child(selector_row)

	var selector_label := Label.new()
	selector_label.text = "Стратегия:"
	selector_row.add_child(selector_label)

	_optimizer_select = OptionButton.new()
	for option in OPTIMIZER_OPTIONS:
		_optimizer_select.add_item(str(option["label"]))
	_optimizer_select.selected = 0
	_optimizer_select.item_selected.connect(_on_optimizer_selected)
	selector_row.add_child(_optimizer_select)

	var picking_row := HFlowContainer.new()
	vbox.add_child(picking_row)

	var picking_label := Label.new()
	picking_label.text = "Комплектация:"
	picking_row.add_child(picking_label)

	_chunk_select = OptionButton.new()
	_chunk_select.item_selected.connect(_on_chunk_selected)
	picking_row.add_child(_chunk_select)

	_prev_step_button = Button.new()
	_prev_step_button.text = "◀"
	_prev_step_button.tooltip_text = "Предыдущий шаг"
	_prev_step_button.pressed.connect(_on_prev_step_pressed)
	picking_row.add_child(_prev_step_button)

	_next_step_button = Button.new()
	_next_step_button.text = "▶"
	_next_step_button.tooltip_text = "Следующий шаг"
	_next_step_button.pressed.connect(_on_next_step_pressed)
	picking_row.add_child(_next_step_button)

	_step_label = Label.new()
	_step_label.text = "—"
	picking_row.add_child(_step_label)

	_auto_step_button = Button.new()
	_auto_step_button.text = "▶ Авто"
	_auto_step_button.tooltip_text = "Автоматически перебирать шаги комплектации"
	_auto_step_button.pressed.connect(_on_auto_step_pressed)
	picking_row.add_child(_auto_step_button)

	var speed_label := Label.new()
	speed_label.text = "Темп:"
	picking_row.add_child(speed_label)

	_auto_speed_select = OptionButton.new()
	for speed_label_item in AUTO_SPEED_LABELS:
		_auto_speed_select.add_item(str(speed_label_item))
	_auto_speed_select.selected = 0
	_auto_speed_select.item_selected.connect(_on_auto_speed_selected)
	picking_row.add_child(_auto_speed_select)

	_set_picking_controls_enabled(false)

	var buttons := HFlowContainer.new()
	vbox.add_child(buttons)

	_solve_button = Button.new()
	_solve_button.text = "Пересчитать"
	_solve_button.pressed.connect(_run_solve)
	buttons.add_child(_solve_button)

	_cancel_button = Button.new()
	_cancel_button.text = "Отменить"
	_cancel_button.pressed.connect(_on_cancel_pressed)
	buttons.add_child(_cancel_button)

	_open_button = Button.new()
	_open_button.text = "Открыть JSON…"
	_open_button.pressed.connect(_on_open_pressed)
	buttons.add_child(_open_button)

	_save_button = Button.new()
	_save_button.text = "Сохранить ответ…"
	_save_button.disabled = true
	_save_button.pressed.connect(_on_save_pressed)
	buttons.add_child(_save_button)

	_file_message = Label.new()
	_file_message.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_file_message.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	_file_message.text = ""
	vbox.add_child(_file_message)

	_open_dialog = FileDialog.new()
	_open_dialog.title = "Открыть JSON-запрос"
	_open_dialog.file_mode = FileDialog.FILE_MODE_OPEN_FILE
	_open_dialog.access = FileDialog.ACCESS_FILESYSTEM
	_open_dialog.filters = PackedStringArray(["*.json ; JSON-файлы"])
	_open_dialog.file_selected.connect(_on_open_file_selected)
	add_child(_open_dialog)

	_save_dialog = FileDialog.new()
	_save_dialog.title = "Сохранить JSON-ответ"
	_save_dialog.file_mode = FileDialog.FILE_MODE_SAVE_FILE
	_save_dialog.access = FileDialog.ACCESS_FILESYSTEM
	_save_dialog.filters = PackedStringArray(["*.json ; JSON-файлы"])
	_save_dialog.current_file = "compacty_response.json"
	_save_dialog.file_selected.connect(_on_save_file_selected)
	add_child(_save_dialog)

	get_viewport().size_changed.connect(_layout_ui)
	_layout_ui()

func _layout_ui() -> void:
	if _panel == null:
		return
	var viewport_size: Vector2 = get_viewport().get_visible_rect().size
	var margin: float = 16.0
	var available_width: float = maxf(240.0, viewport_size.x - margin * 2.0)
	var available_height: float = maxf(180.0, viewport_size.y - margin * 2.0)
	var preferred_width: float = clampf(viewport_size.x * 0.42, 360.0, 720.0)
	var panel_width: float = minf(available_width, preferred_width)
	_panel.position = Vector2(margin, margin)
	_panel.size = Vector2(panel_width, available_height)
	if _status_label != null:
		_status_label.custom_minimum_size = Vector2(maxf(1.0, panel_width - 36.0), 0.0)

func _run_solve() -> void:
	_last_error = ""
	_last_result = {}
	_clear_layout()
	_status_label.text = "Расчёт..."
	_solve_button.disabled = true
	_preset_select.disabled = true
	_optimizer_select.disabled = true
	_open_button.disabled = true
	_save_button.disabled = true
	_set_picking_controls_enabled(false)
	_active_preset_label = _selected_preset_label()

	var preset_index := _preset_select.selected
	var request_text := ""
	if preset_index == _custom_preset_index and _custom_request_text != "":
		request_text = _custom_request_text
	else:
		var preset_path := _selected_preset_path()
		request_text = FileAccess.get_file_as_string(preset_path)
		if request_text.strip_edges() == "":
			_on_solve_failed("Не удалось прочитать %s" % preset_path)
			return

	var host_path := _resolve_host_path()
	if host_path == "":
		_on_solve_failed("Не найден хост Compacty. Соберите его: dotnet build Compacty.slnx -c Release\nИли задайте COMPACTY_HOST.")
		return

	var ok: bool = _client.solve(request_text, host_path, 30.0, _selected_optimizer_spec())
	if not ok:
		_solve_button.disabled = false
		_preset_select.disabled = false
		_optimizer_select.disabled = false
		_open_button.disabled = false
		_save_button.disabled = true

func _on_preset_selected(_index: int) -> void:
	if _suppress_preset_signal:
		return
	if not _client.is_running():
		_run_solve()

func _select_preset_control(index: int) -> void:
	_suppress_preset_signal = true
	_preset_select.selected = index
	_suppress_preset_signal = false

func _on_optimizer_selected(_index: int) -> void:
	if not _client.is_running():
		_run_solve()

func _selected_preset_path() -> String:
	var index := _preset_select.selected
	if index < 0 or index >= PRESET_OPTIONS.size():
		return str(PRESET_OPTIONS[0]["path"])
	return str(PRESET_OPTIONS[index]["path"])

func _selected_preset_label() -> String:
	var index := _preset_select.selected
	if index >= 0 and index < _preset_select.item_count:
		return _preset_select.get_item_text(index)
	return str(PRESET_OPTIONS[0]["label"])

func _selected_optimizer_spec() -> String:
	var index := _optimizer_select.selected
	if index < 0 or index >= OPTIMIZER_OPTIONS.size():
		return str(OPTIMIZER_OPTIONS[0]["spec"])
	return str(OPTIMIZER_OPTIONS[index]["spec"])

func _on_open_pressed() -> void:
	_open_dialog.popup_centered_ratio(0.75)

func _on_open_file_selected(path: String) -> void:
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		_file_message.text = "Не удалось открыть файл: %s" % path
		return
	var text := file.get_as_text()
	file.close()
	if text.strip_edges() == "":
		_file_message.text = "Файл пуст: %s" % path.get_file()
		return

	_custom_request_text = text
	var label := "Свой файл: %s" % path.get_file()
	if _custom_preset_index < 0:
		_preset_select.add_item(label)
		_custom_preset_index = _preset_select.item_count - 1
	else:
		_preset_select.set_item_text(_custom_preset_index, label)
	_select_preset_control(_custom_preset_index)
	_file_message.text = "Выбран файл: %s" % path
	_run_solve()

func _on_save_pressed() -> void:
	if _client.last_response_text == "":
		_file_message.text = "Нет ответа для сохранения."
		return
	_save_dialog.popup_centered_ratio(0.75)

func _on_save_file_selected(path: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		_file_message.text = "Не удалось сохранить файл: %s" % path
		return
	file.store_string(_client.last_response_text)
	file.close()
	_file_message.text = "Ответ сохранён: %s" % path

func _on_cancel_pressed() -> void:
	_client.cancel()
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false
	_open_button.disabled = false
	_save_button.disabled = true

func _on_solve_succeeded(response: Dictionary) -> void:
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false
	_open_button.disabled = false
	_save_button.disabled = _client.last_response_text == ""
	_last_result = response
	_render_response(response)
	_maybe_autotest(true)

func _on_solve_failed(message: String) -> void:
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false
	_open_button.disabled = false
	_save_button.disabled = true
	_set_picking_controls_enabled(false)
	_last_error = message
	_status_label.text = "[b]Ошибка[/b]\n" + _escape_bb(message)
	_maybe_autotest(false)

func _maybe_autotest(success_hint: bool) -> void:
	if OS.get_environment("COMPACTY_AUTOTEST") != "1":
		return
	var ok := false
	if _last_error != "":
		ok = false
		print("COMPACTY_AUTOTEST: FAIL")
		print(_last_error)
	elif _last_result.get("ok", false) == true:
		var status := str(_last_result.get("status", ""))
		print("COMPACTY_AUTOTEST: STATUS=" + status)
		ok = status == "Solved" or status == "PartiallyPlaced" or status == "SolvedBelowTolerance" or status == "PartiallyPlacedBelowTolerance"
	else:
		print("COMPACTY_AUTOTEST: FAIL protocol")
		ok = false
	print("COMPACTY_AUTOTEST: " + ("OK" if ok else "ERROR"))
	get_tree().quit(0 if ok else 1)

func _clear_layout() -> void:
	_stop_auto_play()
	for child in _root_3d.get_children():
		child.queue_free()
	_item_nodes.clear()
	_picking_chunks = []
	_current_chunk_index = 0
	_current_step_index = 0

func _set_picking_controls_enabled(enabled: bool) -> void:
	_picking_controls_enabled = enabled
	var has_chunks := enabled and not _picking_chunks.is_empty()
	_chunk_select.disabled = not has_chunks
	_auto_step_button.disabled = not has_chunks
	_auto_speed_select.disabled = not has_chunks
	if not has_chunks:
		_prev_step_button.disabled = true
		_next_step_button.disabled = true
		_stop_auto_play()

func _setup_picking_controls(response: Dictionary) -> void:
	_chunk_select.clear()
	_picking_chunks = []
	_current_chunk_index = 0
	_current_step_index = 0

	var plan = response.get("pickingPlan", null)
	if typeof(plan) == TYPE_DICTIONARY:
		var chunks = plan.get("chunks", [])
		if typeof(chunks) == TYPE_ARRAY:
			_picking_chunks = chunks

	if _picking_chunks.is_empty():
		_set_picking_controls_enabled(false)
		_step_label.text = "—"
		_update_highlighting("", {})
		return

	for i in _picking_chunks.size():
		var chunk = _picking_chunks[i]
		if typeof(chunk) != TYPE_DICTIONARY:
			continue
		var number := str(chunk.get("number", i + 1))
		var steps = chunk.get("steps", [])
		var count := 0
		if typeof(steps) == TYPE_ARRAY:
			count = steps.size()
		_chunk_select.add_item("Чанк %s (%s)" % [number, str(count)])

	_select_chunk_control(0)
	_set_picking_controls_enabled(true)
	_refresh_picking_view()

func _select_chunk_control(index: int) -> void:
	_suppress_chunk_signal = true
	_chunk_select.selected = index
	_suppress_chunk_signal = false

func _on_chunk_selected(index: int) -> void:
	if _suppress_chunk_signal:
		return
	if index < 0 or index >= _picking_chunks.size():
		return
	_stop_auto_play()
	_current_chunk_index = index
	_current_step_index = 0
	_refresh_picking_view()

func _on_prev_step_pressed() -> void:
	_stop_auto_play()
	if not _picking_controls_enabled or _picking_chunks.is_empty():
		return
	if _current_step_index > 0:
		_current_step_index -= 1
	elif _current_chunk_index > 0:
		_current_chunk_index -= 1
		var steps = _picking_chunks[_current_chunk_index].get("steps", [])
		if typeof(steps) == TYPE_ARRAY:
			_current_step_index = max(0, steps.size() - 1)
		else:
			_current_step_index = 0
		_select_chunk_control(_current_chunk_index)
	else:
		return
	_refresh_picking_view()

func _on_next_step_pressed() -> void:
	_stop_auto_play()
	_advance_step()

func _advance_step() -> bool:
	if not _picking_controls_enabled or _picking_chunks.is_empty():
		return false
	var steps = _picking_chunks[_current_chunk_index].get("steps", [])
	var step_count := 0
	if typeof(steps) == TYPE_ARRAY:
		step_count = steps.size()
	if _current_step_index + 1 < step_count:
		_current_step_index += 1
	elif _current_chunk_index + 1 < _picking_chunks.size():
		_current_chunk_index += 1
		_current_step_index = 0
		_select_chunk_control(_current_chunk_index)
	else:
		return false
	_refresh_picking_view()
	return true

func _on_auto_step_pressed() -> void:
	if _auto_play:
		_stop_auto_play()
		return
	if not _picking_controls_enabled or _picking_chunks.is_empty():
		return
	if not _has_next_step():
		_current_chunk_index = 0
		_current_step_index = 0
		_select_chunk_control(0)
		_refresh_picking_view()
	_auto_play = true
	_auto_timer = 0.0
	_auto_step_button.text = "⏸ Пауза"

func _on_auto_speed_selected(_index: int) -> void:
	_auto_timer = 0.0

func _stop_auto_play() -> void:
	_auto_play = false
	_auto_timer = 0.0
	if _auto_step_button != null:
		_auto_step_button.text = "▶ Авто"

func _current_auto_interval() -> float:
	var index := _auto_speed_select.selected
	if index < 0 or index >= AUTO_SPEED_INTERVALS.size():
		return 1.0
	return float(AUTO_SPEED_INTERVALS[index])

func _has_next_step() -> bool:
	if _picking_chunks.is_empty():
		return false
	var steps = _picking_chunks[_current_chunk_index].get("steps", [])
	var step_count := 0
	if typeof(steps) == TYPE_ARRAY:
		step_count = steps.size()
	if _current_step_index + 1 < step_count:
		return true
	return _current_chunk_index + 1 < _picking_chunks.size()

func _refresh_picking_view() -> void:
	if not _picking_controls_enabled or _picking_chunks.is_empty():
		_update_highlighting("", {})
		_status_label.text = _build_report(_last_result)
		return

	if _current_chunk_index < 0 or _current_chunk_index >= _picking_chunks.size():
		_current_chunk_index = 0
	var chunk: Dictionary = _picking_chunks[_current_chunk_index]
	var steps = chunk.get("steps", [])
	var step_count := 0
	if typeof(steps) == TYPE_ARRAY:
		step_count = steps.size()
	if _current_step_index < 0:
		_current_step_index = 0
	elif step_count == 0:
		_current_step_index = 0
	elif _current_step_index >= step_count:
		_current_step_index = step_count - 1

	var selected_id := ""
	var chunk_ids := {}
	if step_count > 0:
		for s in steps:
			if typeof(s) != TYPE_DICTIONARY:
				continue
			var pl = s.get("placement", {})
			if typeof(pl) == TYPE_DICTIONARY:
				var id := str(pl.get("itemId", ""))
				if id != "":
					chunk_ids[id] = true
		var step = steps[_current_step_index]
		if typeof(step) == TYPE_DICTIONARY:
			var pl = step.get("placement", {})
			if typeof(pl) == TYPE_DICTIONARY:
				selected_id = str(pl.get("itemId", ""))

	_update_highlighting(selected_id, chunk_ids)

	_step_label.text = "Чанк %s · шаг %s/%s" % [
		str(chunk.get("number", _current_chunk_index + 1)),
		str(_current_step_index + 1),
		str(step_count),
	]
	_prev_step_button.disabled = _current_chunk_index == 0 and _current_step_index == 0
	var last_index := _picking_chunks.size() - 1
	var last_steps = _picking_chunks[last_index].get("steps", [])
	var last_count := 0
	if typeof(last_steps) == TYPE_ARRAY:
		last_count = last_steps.size()
	_next_step_button.disabled = _current_chunk_index == last_index and _current_step_index >= max(0, last_count - 1)
	_status_label.text = _build_report(_last_result)

func _update_highlighting(selected_id: String, chunk_ids: Dictionary) -> void:
	for item_id in _item_nodes.keys():
		var entry: Dictionary = _item_nodes[item_id]
		var mesh: MeshInstance3D = entry["mesh"]
		var mat: StandardMaterial3D = mesh.material_override
		var base: Color = entry["color"]
		if item_id == selected_id:
			mat.albedo_color = Color(1.0, 0.82, 0.25)
			mat.emission_enabled = true
			mat.emission = Color(1.0, 0.62, 0.08)
			mat.emission_energy_multiplier = 1.2
		elif chunk_ids.has(item_id):
			mat.albedo_color = base
			mat.emission_enabled = false
		else:
			mat.albedo_color = base.lerp(Color(0.18, 0.19, 0.21), 0.72)
			mat.emission_enabled = false

func _render_response(response: Dictionary) -> void:
	_last_result = response
	_clear_layout()
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_chunk_select.clear()
		_set_picking_controls_enabled(false)
		_step_label.text = "—"
		_status_label.text = "[b]Ошибка протокола[/b]\n" + _escape_bb(msg)
		return

	var layout = response.get("finalLayout", null)
	var pallets: Array = []
	if typeof(layout) == TYPE_DICTIONARY:
		pallets = layout.get("pallets", [])

	var total_width_mm := 0.0
	for p in pallets:
		if typeof(p) != TYPE_DICTIONARY:
			continue
		var spec = p.get("pallet", {})
		total_width_mm += float(spec.get("width", 0))
	total_width_mm += PALLET_GAP_MM * max(0, pallets.size() - 1)
	var cursor_x_mm := -total_width_mm / 2.0

	var type_color_map: Dictionary = {}
	var next_color := 0

	for p in pallets:
		if typeof(p) != TYPE_DICTIONARY:
			continue
		var spec = p.get("pallet", {})
		var pallet_id := str(spec.get("id", ""))
		var pw := float(spec.get("width", 0))
		var pd := float(spec.get("depth", 0))
		var ph := float(spec.get("maxHeight", 0))

		var pallet_node := Node3D.new()
		pallet_node.name = "Pallet_" + _sanitize_name(pallet_id)
		pallet_node.position = Vector3((cursor_x_mm + pw / 2.0) * MM, 0, 0)
		_root_3d.add_child(pallet_node)

		_add_pallet_base(pallet_node, pw, pd)
		_add_pallet_frame(pallet_node, pw, pd, ph)

		var placements: Array = p.get("placements", [])
		for pl in placements:
			if typeof(pl) != TYPE_DICTIONARY:
				continue
			var type_id := str(pl.get("typeId", ""))
			if not type_color_map.has(type_id):
				type_color_map[type_id] = TYPE_COLORS[next_color % TYPE_COLORS.size()]
				next_color += 1
			var color: Color = type_color_map[type_id]
			_add_box(pallet_node, pl, pw, pd, color)

		cursor_x_mm += pw + PALLET_GAP_MM

	_setup_picking_controls(response)
	_status_label.text = _build_report(response)

func _add_pallet_base(parent: Node3D, pw: float, pd: float) -> void:
	var mesh_instance := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(pw * MM, 0.04, pd * MM)
	mesh_instance.mesh = box
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.45, 0.35, 0.24)
	mat.roughness = 0.9
	mesh_instance.material_override = mat
	mesh_instance.position = Vector3(0, -0.02, 0)
	parent.add_child(mesh_instance)

func _add_pallet_frame(parent: Node3D, pw: float, pd: float, ph: float) -> void:
	var mesh_instance := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(pw * MM, ph * MM, pd * MM)
	mesh_instance.mesh = box
	var mat := StandardMaterial3D.new()
	mat.albedo_color = Color(0.6, 0.7, 0.8, 0.08)
	mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	mat.cull_mode = BaseMaterial3D.CULL_DISABLED
	mesh_instance.material_override = mat
	mesh_instance.position = Vector3(0, (ph * MM) / 2.0, 0)
	parent.add_child(mesh_instance)

func _add_box(parent: Node3D, placement: Dictionary, pallet_w: float, pallet_d: float, color: Color) -> void:
	var item_id := str(placement.get("itemId", "item"))
	var origin: Dictionary = placement.get("origin", {})
	var size: Dictionary = placement.get("size", {})
	var ox := float(origin.get("x", 0))
	var oy := float(origin.get("y", 0))
	var oz := float(origin.get("z", 0))
	var sx := float(size.get("width", 0))
	var sy := float(size.get("depth", 0))
	var sz := float(size.get("height", 0))

	var mesh_instance := MeshInstance3D.new()
	var box := BoxMesh.new()
	box.size = Vector3(max(0.001, sx * MM - 0.004), max(0.001, sz * MM - 0.004), max(0.001, sy * MM - 0.004))
	mesh_instance.mesh = box

	var mat := StandardMaterial3D.new()
	mat.albedo_color = color
	mat.roughness = 0.6
	mesh_instance.material_override = mat

	# Engine: X right, Y depth, Z up. Godot: X right, Y up, Z depth.
	# Center pallet in X/Z and place base at Y=0.
	var cx := (ox + sx / 2.0 - pallet_w / 2.0) * MM
	var cy := (oz + sz / 2.0) * MM
	var cz := (oy + sy / 2.0 - pallet_d / 2.0) * MM
	mesh_instance.position = Vector3(cx, cy, cz)
	mesh_instance.name = "Item_" + _sanitize_name(item_id)
	parent.add_child(mesh_instance)
	_item_nodes[item_id] = {"mesh": mesh_instance, "color": color}

	var edges := MeshInstance3D.new()
	var wire := BoxMesh.new()
	wire.size = box.size
	edges.mesh = wire
	var wire_mat := StandardMaterial3D.new()
	wire_mat.albedo_color = Color(0, 0, 0, 0.25)
	wire_mat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	wire_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	wire_mat.cull_mode = BaseMaterial3D.CULL_FRONT
	edges.material_override = wire_mat
	mesh_instance.add_child(edges)

func _build_report(response: Dictionary) -> String:
	var lines: Array[String] = []
	if _active_preset_label != "":
		lines.append("[b]Набор:[/b] %s" % _escape_bb(_active_preset_label))
	var status := str(response.get("status", ""))
	lines.append("[b]Статус:[/b] %s" % _escape_bb(status))

	var optimizer_info = response.get("optimizer", null)
	if typeof(optimizer_info) == TYPE_DICTIONARY:
		lines.append("[b]Стратегия:[/b] %s" % _escape_bb(_optimizer_text(optimizer_info)))

	var eval = response.get("evaluation", null)
	if typeof(eval) == TYPE_DICTIONARY:
		lines.append("[b]Размещено:[/b] %s / %s" % [str(eval.get("placedCount", 0)), str(eval.get("totalItemCount", 0))])
		var pallets = eval.get("pallets", [])
		if typeof(pallets) == TYPE_ARRAY:
			lines.append("[b]Палеты:[/b] %s" % str(pallets.size()))
		var agg = eval.get("aggregate", {})
		if typeof(agg) == TYPE_DICTIONARY:
			lines.append("[b]Free Space (худшая):[/b] %s" % _escape_bb(_ratio_text(agg.get("worstFreeSpace", null))))
			lines.append("[b]Perimeter (худшая):[/b] %s" % _escape_bb(_ratio_text(agg.get("worstPerimeter", null))))
			lines.append("[b]Top deviation (худшая):[/b] %s" % _escape_bb(_ratio_text(agg.get("worstTopDeviation", null))))
			lines.append("[b]Дисбаланс:[/b] %s" % _escape_bb(_ratio_text(agg.get("imbalance", null))))
			lines.append("[b]Использовано палет:[/b] %s" % str(agg.get("usedPalletCount", 0)))

		var gates: Array = eval.get("gateViolations", [])
		if typeof(gates) == TYPE_ARRAY and gates.size() > 0:
			lines.append("[b]Нарушенные ворота:[/b]")
			for g in gates:
				if typeof(g) == TYPE_DICTIONARY:
					lines.append(" • %s / %s: actual=%s limit=%s" % [
						_escape_bb(str(g.get("palletId", ""))),
						_escape_bb(str(g.get("gate", ""))),
						_escape_bb(str(g.get("actual", ""))),
						_escape_bb(str(g.get("limit", ""))),
					])
		var violations: Array = eval.get("violations", [])
		if typeof(violations) == TYPE_ARRAY and violations.size() > 0:
			lines.append("[b]Нарушения:[/b]")
			for v in violations:
				if typeof(v) == TYPE_DICTIONARY:
					lines.append(" • %s: %s" % [_escape_bb(str(v.get("code", ""))), _escape_bb(str(v.get("message", "")))])

	var unplaced: Array = response.get("unplaced", [])
	if typeof(unplaced) == TYPE_ARRAY and unplaced.size() > 0:
		lines.append("[b]Неразмещённые:[/b]")
		for u in unplaced:
			if typeof(u) == TYPE_DICTIONARY:
				var reasons = u.get("rejectionCounts", {})
				lines.append(" • %s (%s) %s" % [
					_escape_bb(str(u.get("itemId", ""))),
					_escape_bb(str(u.get("code", ""))),
					_escape_bb(str(reasons)),
				])

	var plan = response.get("pickingPlan", null)
	if typeof(plan) == TYPE_DICTIONARY:
		var chunks: Array = plan.get("chunks", [])
		if not _picking_chunks.is_empty() and _current_chunk_index >= 0 and _current_chunk_index < _picking_chunks.size():
			var current_chunk: Dictionary = _picking_chunks[_current_chunk_index]
			var current_steps = current_chunk.get("steps", [])
			if typeof(current_steps) == TYPE_ARRAY and _current_step_index >= 0 and _current_step_index < current_steps.size():
				var current_step = current_steps[_current_step_index]
				if typeof(current_step) == TYPE_DICTIONARY:
					var pl = current_step.get("placement", {})
					if typeof(pl) == TYPE_DICTIONARY:
						var origin = pl.get("origin", {})
						lines.append("[b]Текущий шаг:[/b] чанк %s, шаг %s/%s — товар %s" % [
							str(current_chunk.get("number", _current_chunk_index + 1)),
							str(_current_step_index + 1),
							str(current_steps.size()),
							_escape_bb(str(pl.get("itemId", ""))),
						])
						lines.append(" • палета %s, позиция (%s, %s, %s), ориентация %s" % [
							_escape_bb(str(pl.get("palletId", ""))),
							str(origin.get("x", 0)),
							str(origin.get("y", 0)),
							str(origin.get("z", 0)),
							_escape_bb(str(pl.get("orientation", ""))),
						])
		lines.append("[b]Чанки комплектации:[/b] %s" % str(chunks.size()))
		for c in chunks:
			if typeof(c) == TYPE_DICTIONARY:
				var steps: Array = c.get("steps", [])
				lines.append(" • чанк %s: товаров=%s, объём=%s мм³" % [str(c.get("number", "")), str(steps.size()), str(c.get("totalVolumeMm3", ""))])
		var notes: Array = plan.get("notes", [])
		if notes.size() > 0:
			lines.append("[b]Пометки:[/b] %s" % str(notes.size()))
			for n in notes:
				if typeof(n) == TYPE_DICTIONARY:
					lines.append(" • %s" % _escape_bb(str(n.get("text", ""))))

	var diag = response.get("diagnostics", null)
	if typeof(diag) == TYPE_DICTIONARY:
		lines.append("[b]Диагностика:[/b] evaluated=%s, accepted=%s, processed=%s" % [
			str(diag.get("candidatesEvaluated", 0)),
			str(diag.get("candidatesAccepted", 0)),
			str(diag.get("itemsProcessed", 0)),
		])

	return "\n".join(lines)

func _optimizer_text(optimizer_info: Dictionary) -> String:
	var optimizer_id := str(optimizer_info.get("id", ""))
	if optimizer_id == "beam-search":
		var width = optimizer_info.get("beamWidth", null)
		if width != null:
			return "Beam Search (ширина %s)" % str(width)
		return "Beam Search"
	if optimizer_id == "greedy-extreme-points":
		return "Greedy + EP"
	if optimizer_id == "layer-based":
		return "Layer-Based"
	return optimizer_id

func _ratio_text(value) -> String:
	if value == null:
		return "n/a"
	return str(value)

func _escape_bb(text: String) -> String:
	return text.replace("[", "[lb]")

func _sanitize_name(text: String) -> String:
	var out := ""
	for i in text.length():
		var ch := text[i]
		var code := ch.unicode_at(0)
		var is_alpha := (code >= 65 and code <= 90) or (code >= 97 and code <= 122)
		var is_digit := code >= 48 and code <= 57
		if is_alpha or is_digit or ch == "_":
			out += ch
		else:
			out += "_"
	return out if out != "" else "id"

func _resolve_host_path() -> String:
	var env_path := OS.get_environment("COMPACTY_HOST").strip_edges()
	if env_path != "":
		return env_path

	var repo_root := ProjectSettings.globalize_path("res://").path_join("../..").simplify_path()
	var candidates: Array[String] = []
	var exe_name := "Compacty.Palletization.Host.exe"
	var bin_name := "Compacty.Palletization.Host"
	candidates.append(repo_root.path_join("artifacts/host").path_join(exe_name))
	candidates.append(repo_root.path_join("artifacts/host").path_join(bin_name))
	candidates.append(repo_root.path_join("src/Compacty.Palletization.Host/bin/Release/net11.0").path_join(exe_name))
	candidates.append(repo_root.path_join("src/Compacty.Palletization.Host/bin/Release/net11.0").path_join(bin_name))
	candidates.append(repo_root.path_join("src/Compacty.Palletization.Host/bin/Debug/net11.0").path_join(exe_name))
	candidates.append(repo_root.path_join("src/Compacty.Palletization.Host/bin/Debug/net11.0").path_join(bin_name))

	for p in candidates:
		if FileAccess.file_exists(p):
			return p
	return ""

func _update_camera() -> void:
	var x := _orbit_distance * cos(_orbit_pitch) * sin(_orbit_yaw)
	var y := _orbit_distance * sin(_orbit_pitch)
	var z := _orbit_distance * cos(_orbit_pitch) * cos(_orbit_yaw)
	_camera.position = Vector3(x, y, z)
	_camera.look_at(_camera_pivot.position, Vector3.UP)

func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT:
			_dragging = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_orbit_distance = max(1.5, _orbit_distance - 0.3)
			_update_camera()
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_orbit_distance = min(12.0, _orbit_distance + 0.3)
			_update_camera()
	elif event is InputEventMouseMotion and _dragging:
		var mm := event as InputEventMouseMotion
		_orbit_yaw -= mm.relative.x * 0.005
		_orbit_pitch = clamp(_orbit_pitch + mm.relative.y * 0.005, -0.2, 1.2)
		_auto_rotate = false
		_update_camera()

func _process(delta: float) -> void:
	if _auto_rotate and not _dragging:
		_orbit_yaw += delta * 0.15
		_update_camera()
	if _auto_play:
		_auto_timer += delta
		if _auto_timer >= _current_auto_interval():
			_auto_timer = 0.0
			if not _advance_step():
				_stop_auto_play()
