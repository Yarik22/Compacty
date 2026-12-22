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
const ORIENTATION_ORDER := ["WDH", "DWH", "WHD", "HWD", "DHW", "HDW"]
const RECORD_PATH := "user://compacty_game_records.json"
const MAGNET_RADIUS_MM := 25.0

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

var _selector_row: HFlowContainer
var _picking_row: HFlowContainer
var _game_settings_row: HFlowContainer
var _game_move_row: HFlowContainer
var _game_start_button: Button
var _game_skip_limit_spin: SpinBox
var _game_skip_label: Label
var _game_pallet_select: OptionButton
var _game_orientation_select: OptionButton
var _game_x_spin: SpinBox
var _game_y_spin: SpinBox
var _game_z_spin: SpinBox
var _game_place_button: Button
var _game_skip_button: Button
var _game_undo_button: Button
var _game_ghost: MeshInstance3D
var _game_ghost_material: StandardMaterial3D
var _game_reason_label: Label3D
var _game_preview_reason := ""
var _pick_surfaces: Array = []
var _pallet_render_info: Dictionary = {}
var _game_history: Array = []
var _dragged_distance := 0.0
var _click_candidate := false
var _game_timer_started := false
var _pending_action := "auto"
var _game_settings: Dictionary = {
	"minSupportRatio": 1.0,
	"supportTolerance": 0.0,
	"overhangToleranceMm": 0,
	"heightToleranceMm": 0,
}
var _game_items_by_id: Dictionary = {}
var _game_optimizer_spec := "beam:4"
var _game_compare_label := "Beam Search (4)"
var _game_manual_response_text := ""
var _game_finish_report := ""
var _game_auto_summary := ""
var _game_compare_summary := ""
var _game_finish_score := 0
var _game_compare_started_ms := 0
var _game_active := false
var _game_waiting := false
var _game_finished := false
var _game_message := ""
var _game_request_text := ""
var _game_items: Array = []
var _game_types: Dictionary = {}
var _game_pallets: Array = []
var _game_placements: Array = []
var _game_unplaced: Array = []
var _game_current_index := 0
var _game_skipped_volume := 0
var _game_total_volume := 0
var _game_skip_limit_volume := 0
var _game_elapsed_sec := 0.0
var _game_final_elapsed_ms := 0
var _game_last_timer_tenth := -1
var _game_pending_candidate: Dictionary = {}
var _game_records: Dictionary = {}
var _game_record_text := ""
var _game_result_text := ""

var _last_result: Dictionary = {}
var _last_error: String = ""

func _ready() -> void:
	add_child(_client)
	_client.solve_succeeded.connect(_on_solve_succeeded)
	_client.solve_failed.connect(_on_solve_failed)
	_load_game_records()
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

	_game_ghost = MeshInstance3D.new()
	_game_ghost.mesh = BoxMesh.new()
	_game_ghost_material = StandardMaterial3D.new()
	_game_ghost_material.albedo_color = Color(0.30, 0.90, 0.55, 0.42)
	_game_ghost_material.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	_game_ghost_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	_game_ghost_material.cull_mode = BaseMaterial3D.CULL_DISABLED
	_game_ghost.material_override = _game_ghost_material
	_game_ghost.visible = false
	add_child(_game_ghost)

	_game_reason_label = Label3D.new()
	_game_reason_label.font_size = 44
	_game_reason_label.outline_size = 10
	_game_reason_label.pixel_size = 0.0028
	_game_reason_label.modulate = Color(1.0, 0.70, 0.60)
	_game_reason_label.outline_modulate = Color(0.05, 0.06, 0.07, 0.95)
	_game_reason_label.billboard = BaseMaterial3D.BILLBOARD_ENABLED
	_game_reason_label.no_depth_test = true
	_game_reason_label.visible = false
	add_child(_game_reason_label)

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
	_selector_row = selector_row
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
	_picking_row = picking_row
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

	_game_settings_row = HFlowContainer.new()
	vbox.add_child(_game_settings_row)

	var game_label := Label.new()
	game_label.text = "Игра:"
	_game_settings_row.add_child(game_label)

	_game_start_button = Button.new()
	_game_start_button.text = "▶ Играть вручную"
	_game_start_button.pressed.connect(_on_game_start_pressed)
	_game_settings_row.add_child(_game_start_button)

	var skip_limit_label := Label.new()
	skip_limit_label.text = "Лимит пропуска, %:"
	_game_settings_row.add_child(skip_limit_label)

	_game_skip_limit_spin = SpinBox.new()
	_game_skip_limit_spin.min_value = 0.0
	_game_skip_limit_spin.max_value = 100.0
	_game_skip_limit_spin.step = 5.0
	_game_skip_limit_spin.value = 20.0
	_game_skip_limit_spin.custom_minimum_size = Vector2(90, 0)
	_game_skip_limit_spin.value_changed.connect(_on_game_skip_limit_changed)
	_game_settings_row.add_child(_game_skip_limit_spin)

	_game_skip_label = Label.new()
	_game_skip_label.text = "Пропущено: 0% из 20%"
	_game_settings_row.add_child(_game_skip_label)

	_game_move_row = HFlowContainer.new()
	vbox.add_child(_game_move_row)
	_game_move_row.visible = false

	var pallet_label := Label.new()
	pallet_label.text = "Палета:"
	_game_move_row.add_child(pallet_label)

	_game_pallet_select = OptionButton.new()
	_game_move_row.add_child(_game_pallet_select)

	var orientation_label := Label.new()
	orientation_label.text = "Ориентация:"
	_game_move_row.add_child(orientation_label)

	_game_orientation_select = OptionButton.new()
	_game_move_row.add_child(_game_orientation_select)

	var x_label := Label.new()
	x_label.text = "X:"
	_game_move_row.add_child(x_label)

	_game_x_spin = _new_axis_spin()
	_game_move_row.add_child(_game_x_spin)
	_game_x_spin.tooltip_text = "Координата X, шаг 10 мм (можно кликнуть по сцене)"

	var y_label := Label.new()
	y_label.text = "Y:"
	_game_move_row.add_child(y_label)

	_game_y_spin = _new_axis_spin()
	_game_move_row.add_child(_game_y_spin)

	var z_label := Label.new()
	z_label.text = "Z:"
	_game_move_row.add_child(z_label)

	_game_z_spin = _new_axis_spin()
	_game_move_row.add_child(_game_z_spin)

	_game_place_button = Button.new()
	_game_place_button.text = "Поставить"
	_game_place_button.tooltip_text = "Поставить товар (или кликнуть по палете/коробке в сцене)"
	_game_place_button.pressed.connect(_on_game_place_pressed)
	_game_move_row.add_child(_game_place_button)

	_game_skip_button = Button.new()
	_game_skip_button.text = "Пропустить"
	_game_skip_button.pressed.connect(_on_game_skip_pressed)
	_game_move_row.add_child(_game_skip_button)

	_game_undo_button = Button.new()
	_game_undo_button.text = "↶ Назад"
	_game_undo_button.tooltip_text = "Отменить последний ход"
	_game_undo_button.disabled = true
	_game_undo_button.pressed.connect(_on_game_undo_pressed)
	_game_move_row.add_child(_game_undo_button)

	_game_pallet_select.item_selected.connect(_on_game_pallet_selected)
	_game_orientation_select.item_selected.connect(_on_game_orientation_selected)
	_game_x_spin.value_changed.connect(_on_game_axis_changed)
	_game_y_spin.value_changed.connect(_on_game_axis_changed)
	_game_z_spin.value_changed.connect(_on_game_axis_changed)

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

func _new_axis_spin() -> SpinBox:
	var spin := SpinBox.new()
	spin.min_value = -10000.0
	spin.max_value = 10000.0
	spin.step = 10.0
	spin.value = 0.0
	spin.suffix = " мм"
	spin.custom_minimum_size = Vector2(96, 0)
	return spin

func _run_solve() -> void:
	_pending_action = "auto"
	_last_error = ""
	_last_result = {}
	_clear_layout()
	_game_active = false
	_game_finished = false
	_game_waiting = false
	_game_timer_started = false
	_click_candidate = false
	_game_history = []
	_game_message = ""
	_game_manual_response_text = ""
	_game_finish_report = ""
	_game_auto_summary = ""
	_game_compare_summary = ""
	_game_finish_score = 0
	_game_start_button.disabled = false
	_game_move_row.visible = false
	_selector_row.visible = true
	_picking_row.visible = true
	_game_start_button.text = "▶ Играть вручную"
	_status_label.text = "Расчёт..."
	_solve_button.disabled = true
	_preset_select.disabled = true
	_optimizer_select.disabled = true
	_open_button.disabled = true
	_save_button.disabled = true
	_set_picking_controls_enabled(false)
	_active_preset_label = _selected_preset_label()

	var request_text := _resolve_selected_request_text()
	if request_text == "":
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

func _resolve_selected_request_text() -> String:
	var preset_index := _preset_select.selected
	if preset_index == _custom_preset_index and _custom_request_text != "":
		return _custom_request_text
	var preset_path := _selected_preset_path()
	var text := FileAccess.get_file_as_string(preset_path)
	if text.strip_edges() == "":
		_on_solve_failed("Не удалось прочитать %s" % preset_path)
		return ""
	return text

func _on_game_start_pressed() -> void:
	if _game_active:
		if _game_waiting:
			return
		_exit_game()
	else:
		_start_game()

func _start_game() -> void:
	if _game_active or _client.is_running():
		return
	var request_text := _resolve_selected_request_text()
	if request_text == "":
		return
	_active_preset_label = _selected_preset_label()
	_game_request_text = request_text
	if not _parse_game_request(request_text):
		_file_message.text = "Не удалось начать игру: проверьте JSON-запрос."
		return

	_game_message = ""
	_game_result_text = ""
	_game_record_text = _record_text_for(_active_preset_label)
	_game_placements = []
	_game_unplaced = []
	_game_history = []
	_game_current_index = 0
	_game_skipped_volume = 0
	_game_elapsed_sec = 0.0
	_game_final_elapsed_ms = 0
	_game_last_timer_tenth = -1
	_game_waiting = false
	_game_pending_candidate = {}
	_game_timer_started = false
	_game_skip_limit_volume = _compute_skip_limit_volume()
	_game_active = true
	_game_finished = false
	_game_manual_response_text = ""
	_game_finish_report = ""
	_game_auto_summary = ""
	_game_compare_summary = ""
	_game_finish_score = 0
	_game_optimizer_spec = _selected_optimizer_spec()
	var optimizer_idx := _optimizer_select.selected
	_game_compare_label = _optimizer_select.get_item_text(optimizer_idx) if optimizer_idx >= 0 else _game_optimizer_spec
	_last_result = {}
	_last_error = ""
	_clear_layout()
	_pending_action = "auto"
	_solve_button.disabled = true
	_preset_select.disabled = true
	_optimizer_select.disabled = true
	_open_button.disabled = true
	_save_button.disabled = true
	_cancel_button.disabled = true
	_set_picking_controls_enabled(false)
	_selector_row.visible = false
	_picking_row.visible = false
	_game_move_row.visible = true
	_game_start_button.text = "✖ Выйти"
	_populate_game_pallets()
	_file_message.text = ""
	_prepare_current_game_item()
	_send_game_evaluation(_game_layout_json([]), "game_start")
	if not _game_waiting:
		_game_timer_started = true

func _exit_game() -> void:
	_game_active = false
	_game_waiting = false
	_game_timer_started = false
	_game_message = ""
	_game_result_text = ""
	_game_history = []
	_click_candidate = false
	_dragging = false
	_game_move_row.visible = false
	_game_start_button.text = "▶ Играть вручную"
	_selector_row.visible = true
	_picking_row.visible = true
	_cancel_button.disabled = false
	_hide_game_ghost()
	_run_solve()

func _parse_game_request(request_text: String) -> bool:
	var parsed = JSON.parse_string(request_text)
	if typeof(parsed) != TYPE_DICTIONARY:
		return false
	var root: Dictionary = parsed
	var pallets_raw = root.get("pallets", null)
	var types_raw = root.get("itemTypes", null)
	var items_raw = root.get("items", null)
	if typeof(pallets_raw) != TYPE_ARRAY or typeof(types_raw) != TYPE_ARRAY or typeof(items_raw) != TYPE_ARRAY:
		return false

	_game_pallets = []
	for p in pallets_raw:
		if typeof(p) != TYPE_DICTIONARY:
			continue
		var pallet: Dictionary = p
		var pallet_id := str(pallet.get("id", ""))
		var width := int(pallet.get("width", 0))
		var depth := int(pallet.get("depth", 0))
		var max_height := int(pallet.get("maxHeight", 0))
		if pallet_id == "" or width <= 0 or depth <= 0 or max_height <= 0:
			return false
		_game_pallets.append({
			"id": pallet_id,
			"width": width,
			"depth": depth,
			"maxHeight": max_height,
		})
	if _game_pallets.is_empty():
		return false

	_game_types = {}
	for t in types_raw:
		if typeof(t) != TYPE_DICTIONARY:
			continue
		var typ: Dictionary = t
		var type_id := str(typ.get("id", ""))
		if type_id == "":
			return false
		var size_raw = typ.get("size", null)
		if typeof(size_raw) != TYPE_DICTIONARY:
			return false
		var size: Dictionary = size_raw
		var width := int(size.get("width", 0))
		var depth := int(size.get("depth", 0))
		var height := int(size.get("height", 0))
		if width <= 0 or depth <= 0 or height <= 0:
			return false
		var allowed_raw = typ.get("allowedOrientations", null)
		var allowed: Array = []
		if typeof(allowed_raw) == TYPE_ARRAY:
			for o in allowed_raw:
				allowed.append(str(o).to_upper())
		else:
			allowed = ORIENTATION_ORDER.duplicate()
		var type_tags := {}
		var tags_raw = typ.get("tags", null)
		if typeof(tags_raw) == TYPE_ARRAY:
			for tag in tags_raw:
				type_tags[str(tag)] = true
		_game_types[type_id] = {
			"width": width,
			"depth": depth,
			"height": height,
			"allowedOrientations": allowed,
			"tags": type_tags,
		}

	_game_items = []
	_game_items_by_id = {}
	_game_total_volume = 0
	for it in items_raw:
		if typeof(it) != TYPE_DICTIONARY:
			continue
		var item_dict: Dictionary = it
		var item_id := str(item_dict.get("id", ""))
		var type_id := str(item_dict.get("typeId", ""))
		if item_id == "" or not _game_types.has(type_id):
			return false
		var type_data: Dictionary = _game_types[type_id]
		var width := int(type_data.get("width", 0))
		var depth := int(type_data.get("depth", 0))
		var height := int(type_data.get("height", 0))
		var volume := width * depth * height
		var allowed_for_item: Array = []
		var allowed_override = item_dict.get("allowedOrientations", null)
		if typeof(allowed_override) == TYPE_ARRAY:
			for o in allowed_override:
				allowed_for_item.append(str(o).to_upper())
		else:
			var type_allowed = type_data.get("allowedOrientations", [])
			if typeof(type_allowed) == TYPE_ARRAY:
				allowed_for_item = type_allowed.duplicate()
			else:
				allowed_for_item = ORIENTATION_ORDER.duplicate()
		var item_tags: Dictionary = {}
		var type_tags_raw = type_data.get("tags", {})
		if typeof(type_tags_raw) == TYPE_DICTIONARY:
			item_tags = type_tags_raw.duplicate()
		var extra_tags_raw = item_dict.get("extraTags", null)
		if typeof(extra_tags_raw) == TYPE_ARRAY:
			for tag in extra_tags_raw:
				item_tags[str(tag)] = true
		var item_data := {
			"id": item_id,
			"typeId": type_id,
			"width": width,
			"depth": depth,
			"height": height,
			"volume": volume,
			"allowedOrientations": allowed_for_item,
			"tags": item_tags,
		}
		_game_items.append(item_data)
		_game_items_by_id[item_id] = item_data
		_game_total_volume += volume

	_game_settings = {
		"minSupportRatio": 1.0,
		"supportTolerance": 0.0,
		"overhangToleranceMm": 0,
		"heightToleranceMm": 0,
	}
	var settings_raw = root.get("settings", null)
	if typeof(settings_raw) == TYPE_DICTIONARY:
		var settings: Dictionary = settings_raw
		var support_raw = settings.get("support", null)
		if typeof(support_raw) == TYPE_DICTIONARY:
			var support: Dictionary = support_raw
			_game_settings["minSupportRatio"] = _parse_game_ratio(support.get("minSupportRatio", null), 1.0)
			_game_settings["supportTolerance"] = _parse_game_ratio(support.get("supportTolerance", null), 0.0)
		var boundaries_raw = settings.get("boundaries", null)
		if typeof(boundaries_raw) == TYPE_DICTIONARY:
			var boundaries: Dictionary = boundaries_raw
			_game_settings["overhangToleranceMm"] = int(boundaries.get("overhangToleranceMm", 0))
			_game_settings["heightToleranceMm"] = int(boundaries.get("heightToleranceMm", 0))

	return not _game_items.is_empty()

func _parse_game_ratio(value, fallback: float) -> float:
	if typeof(value) == TYPE_STRING:
		var text := str(value).strip_edges()
		var slash := text.find("/")
		if slash >= 0:
			var num_text := text.substr(0, slash).strip_edges()
			var den_text := text.substr(slash + 1).strip_edges()
			if num_text.is_valid_float() and den_text.is_valid_float():
				var den := den_text.to_float()
				if den > 0.0:
					return num_text.to_float() / den
			return fallback
		if text.is_valid_float():
			return text.to_float()
		return fallback
	if typeof(value) == TYPE_FLOAT or typeof(value) == TYPE_INT:
		return float(value)
	return fallback

func _apply_orientation(orientation: String, size: Dictionary) -> Vector3i:
	var w := int(size.get("width", 0))
	var d := int(size.get("depth", 0))
	var h := int(size.get("height", 0))
	match orientation:
		"DWH":
			return Vector3i(d, w, h)
		"WHD":
			return Vector3i(w, h, d)
		"HWD":
			return Vector3i(h, w, d)
		"DHW":
			return Vector3i(d, h, w)
		"HDW":
			return Vector3i(h, d, w)
		_:
			return Vector3i(w, d, h)

func _populate_game_pallets() -> void:
	_game_pallet_select.clear()
	for p in _game_pallets:
		var pallet: Dictionary = p
		var index := _game_pallet_select.item_count
		_game_pallet_select.add_item("%s (%d×%d×%d)" % [
			str(pallet["id"]),
			int(pallet["width"]),
			int(pallet["depth"]),
			int(pallet["maxHeight"]),
		])
		_game_pallet_select.set_item_metadata(index, str(pallet["id"]))
	_game_pallet_select.selected = 0

func _populate_orientation_select(item: Dictionary) -> void:
	_game_orientation_select.clear()
	var allowed_names: Array = []
	var allowed_raw = item.get("allowedOrientations", [])
	if typeof(allowed_raw) == TYPE_ARRAY:
		allowed_names = allowed_raw
	var size := {
		"width": int(item.get("width", 0)),
		"depth": int(item.get("depth", 0)),
		"height": int(item.get("height", 0)),
	}
	var seen := {}
	for orientation_name in ORIENTATION_ORDER:
		if not allowed_names.has(orientation_name):
			continue
		var oriented := _apply_orientation(str(orientation_name), size)
		var key := "%d:%d:%d" % [oriented.x, oriented.y, oriented.z]
		if seen.has(key):
			continue
		seen[key] = true
		var index := _game_orientation_select.item_count
		_game_orientation_select.add_item("%s (%d×%d×%d)" % [
			str(orientation_name), oriented.x, oriented.y, oriented.z,
		])
		_game_orientation_select.set_item_metadata(index, str(orientation_name))
	if _game_orientation_select.item_count == 0:
		_game_orientation_select.add_item("WDH")
		_game_orientation_select.set_item_metadata(0, "WDH")
	_game_orientation_select.selected = 0

func _prepare_current_game_item() -> void:
	if not _game_active:
		return
	if _game_current_index >= _game_items.size():
		_finish_game()
		return
	var item: Dictionary = _game_items[_game_current_index]
	_populate_orientation_select(item)
	_game_x_spin.value = 0.0
	_game_y_spin.value = 0.0
	_game_z_spin.value = 0.0
	_set_game_move_enabled(true)
	_update_game_report()
	_update_game_preview()

func _set_game_move_enabled(enabled: bool) -> void:
	var usable := enabled and _game_active and not _game_waiting
	_game_pallet_select.disabled = not usable
	_game_orientation_select.disabled = not usable
	_game_x_spin.editable = usable
	_game_y_spin.editable = usable
	_game_z_spin.editable = usable
	_game_place_button.disabled = not usable
	_game_undo_button.disabled = not usable or _game_history.is_empty()
	if not usable:
		_hide_game_ghost()
	_update_game_skip_controls()

func _game_skip_progress_text() -> String:
	var total := maxi(1, _game_total_volume)
	var percent := int(round(100.0 * float(_game_skipped_volume) / float(total)))
	return "%d%% из %d%%" % [percent, int(_game_skip_limit_spin.value)]

func _update_game_skip_controls() -> void:
	var usable := _game_active and not _game_waiting and _game_current_index < _game_items.size()
	var volume := 0
	if _game_current_index >= 0 and _game_current_index < _game_items.size():
		var item: Dictionary = _game_items[_game_current_index]
		volume = int(item.get("volume", 0))
	_game_skip_button.disabled = not usable or (_game_skipped_volume + volume > _game_skip_limit_volume)
	_game_skip_label.text = "Пропущено: %s" % _game_skip_progress_text()
	_game_skip_label.tooltip_text = "%d / %d мм³" % [_game_skipped_volume, _game_skip_limit_volume]

func _compute_skip_limit_volume() -> int:
	var percent := float(_game_skip_limit_spin.value)
	return int(floor(float(_game_total_volume) * percent / 100.0))

func _on_game_skip_limit_changed(_value: float) -> void:
	if _game_total_volume > 0:
		_game_skip_limit_volume = _compute_skip_limit_volume()
	_update_game_skip_controls()
	if _game_active:
		_update_game_report()

func _on_game_place_pressed() -> void:
	if not _game_active or _game_waiting or _game_current_index >= _game_items.size():
		return
	var pallet_idx := _game_pallet_select.selected
	var orientation_idx := _game_orientation_select.selected
	if pallet_idx < 0 or orientation_idx < 0:
		return
	var item: Dictionary = _game_items[_game_current_index]
	var candidate := {
		"itemId": str(item["id"]),
		"palletId": str(_game_pallet_select.get_item_metadata(pallet_idx)),
		"orientation": str(_game_orientation_select.get_item_metadata(orientation_idx)),
		"origin": {
			"x": int(round(_game_x_spin.value)),
			"y": int(round(_game_y_spin.value)),
			"z": int(round(_game_z_spin.value)),
		},
	}
	_game_pending_candidate = candidate
	var placements: Array = []
	for p in _game_placements:
		placements.append(p)
	placements.append(candidate)
	var layout_json := _game_layout_json(placements)
	_send_game_evaluation(layout_json, "game_move")

func _on_game_skip_pressed() -> void:
	if not _game_active or _game_waiting or _game_current_index >= _game_items.size():
		return
	var item: Dictionary = _game_items[_game_current_index]
	var volume := int(item.get("volume", 0))
	if _game_skipped_volume + volume > _game_skip_limit_volume:
		_game_message = "Нельзя пропустить: лимит пропускаемого объёма исчерпан."
		_update_game_report()
		return
	_push_game_history()
	_game_message = ""
	_game_unplaced.append(str(item["id"]))
	_game_skipped_volume += volume
	_game_current_index += 1
	_update_game_skip_controls()
	if _game_current_index >= _game_items.size():
		_finish_game()
	else:
		_prepare_current_game_item()

func _on_game_pallet_selected(_index: int) -> void:
	_update_game_preview()
	_update_game_report()

func _on_game_orientation_selected(_index: int) -> void:
	_update_game_preview()

func _on_game_axis_changed(_value: float) -> void:
	_update_game_preview()

func _select_game_pallet(pallet_id: String) -> void:
	for i in _game_pallet_select.item_count:
		if str(_game_pallet_select.get_item_metadata(i)) == pallet_id:
			if _game_pallet_select.selected != i:
				_game_pallet_select.selected = i
			return

func _current_item_oriented_size() -> Vector3i:
	if _game_current_index < 0 or _game_current_index >= _game_items.size():
		return Vector3i.ZERO
	var orientation_idx := _game_orientation_select.selected
	if orientation_idx < 0:
		return Vector3i.ZERO
	var item: Dictionary = _game_items[_game_current_index]
	var orientation_name := str(_game_orientation_select.get_item_metadata(orientation_idx))
	return _apply_orientation(orientation_name, {
		"width": int(item.get("width", 0)),
		"depth": int(item.get("depth", 0)),
		"height": int(item.get("height", 0)),
	})

func _update_game_hover(mouse_pos: Vector2) -> void:
	if not _game_active or _game_waiting:
		return
	if _panel != null and _panel.get_global_rect().has_point(mouse_pos):
		return
	var hit := _find_snap_surface(mouse_pos)
	if hit.is_empty():
		var had_reason := _game_preview_reason != ""
		_hide_game_ghost()
		if had_reason and _game_active and not _game_waiting:
			_update_game_report()
		return
	_select_game_pallet(str(hit.get("pallet_id", "")))
	_game_x_spin.value = float(int(hit.get("x", 0)))
	_game_y_spin.value = float(int(hit.get("y", 0)))
	_game_z_spin.value = float(int(hit.get("z", 0)))
	_update_game_preview()

func _on_scene_clicked(mouse_pos: Vector2) -> void:
	if not _game_active or _game_waiting:
		return
	_update_game_hover(mouse_pos)
	if _game_ghost.visible:
		_on_game_place_pressed()

func _ray_aabb_t(ray_origin: Vector3, ray_dir: Vector3, min_v: Vector3, max_v: Vector3) -> float:
	var t_min := 0.0
	var t_max := INF
	if absf(ray_dir.x) < 0.00000001:
		if ray_origin.x < min_v.x or ray_origin.x > max_v.x:
			return -1.0
	else:
		var tx1 := (min_v.x - ray_origin.x) / ray_dir.x
		var tx2 := (max_v.x - ray_origin.x) / ray_dir.x
		if tx1 > tx2:
			var swap_x := tx1
			tx1 = tx2
			tx2 = swap_x
		t_min = maxf(t_min, tx1)
		t_max = minf(t_max, tx2)
		if t_min > t_max:
			return -1.0
	if absf(ray_dir.y) < 0.00000001:
		if ray_origin.y < min_v.y or ray_origin.y > max_v.y:
			return -1.0
	else:
		var ty1 := (min_v.y - ray_origin.y) / ray_dir.y
		var ty2 := (max_v.y - ray_origin.y) / ray_dir.y
		if ty1 > ty2:
			var swap_y := ty1
			ty1 = ty2
			ty2 = swap_y
		t_min = maxf(t_min, ty1)
		t_max = minf(t_max, ty2)
		if t_min > t_max:
			return -1.0
	if absf(ray_dir.z) < 0.00000001:
		if ray_origin.z < min_v.z or ray_origin.z > max_v.z:
			return -1.0
	else:
		var tz1 := (min_v.z - ray_origin.z) / ray_dir.z
		var tz2 := (max_v.z - ray_origin.z) / ray_dir.z
		if tz1 > tz2:
			var swap_z := tz1
			tz1 = tz2
			tz2 = swap_z
		t_min = maxf(t_min, tz1)
		t_max = minf(t_max, tz2)
		if t_min > t_max:
			return -1.0
	if t_max < 0.0:
		return -1.0
	return t_min

func _find_snap_surface(mouse_pos: Vector2) -> Dictionary:
	if _pick_surfaces.is_empty():
		return {}
	var camera := get_viewport().get_camera_3d()
	if camera == null:
		return {}
	var ray_origin := camera.project_ray_origin(mouse_pos)
	var ray_dir := camera.project_ray_normal(mouse_pos)
	if ray_dir.y >= -0.0001:
		return {}

	var box_t := INF
	var box_surface: Dictionary = {}
	for raw in _pick_surfaces:
		if typeof(raw) != TYPE_DICTIONARY:
			continue
		var raw_surface: Dictionary = raw
		if not bool(raw_surface.get("is_box", false)):
			continue
		var min_v := Vector3(
			float(raw_surface.get("min_x", 0.0)),
			float(raw_surface.get("min_y", 0.0)),
			float(raw_surface.get("min_z", 0.0)))
		var max_v := Vector3(
			float(raw_surface.get("max_x", 0.0)),
			float(raw_surface.get("max_y", 0.0)),
			float(raw_surface.get("max_z", 0.0)))
		var t_box := _ray_aabb_t(ray_origin, ray_dir, min_v, max_v)
		if t_box >= 0.0 and t_box < box_t:
			box_t = t_box
			box_surface = raw_surface

	var best_t := -1.0
	var best_surface: Dictionary = {}
	var hit_point := Vector3.ZERO
	if not box_surface.is_empty():
		best_surface = box_surface
		hit_point = ray_origin + ray_dir * box_t
	else:
		for raw in _pick_surfaces:
			if typeof(raw) != TYPE_DICTIONARY:
				continue
			var surface: Dictionary = raw
			if bool(surface.get("is_box", false)):
				continue
			var world_y := float(surface.get("world_y", 0.0))
			var t := (world_y - ray_origin.y) / ray_dir.y
			if t <= 0.0:
				continue
			var point: Vector3 = ray_origin + ray_dir * t
			var min_x := float(surface.get("min_x", 0.0))
			var max_x := float(surface.get("max_x", 0.0))
			var min_z := float(surface.get("min_z", 0.0))
			var max_z := float(surface.get("max_z", 0.0))
			if point.x < min_x - 0.0001 or point.x > max_x + 0.0001:
				continue
			if point.z < min_z - 0.0001 or point.z > max_z + 0.0001:
				continue
			if best_t < 0.0 or t < best_t:
				best_t = t
				best_surface = surface
				hit_point = point
	if best_surface.is_empty():
		return {}

	var node_x := float(best_surface.get("node_x", 0.0))
	var pallet_width := float(best_surface.get("width", 0.0))
	var pallet_depth := float(best_surface.get("depth", 0.0))
	var pallet_id := str(best_surface.get("pallet_id", ""))
	var engine_x := (hit_point.x - node_x) * 1000.0 + pallet_width / 2.0
	var engine_y := hit_point.z * 1000.0 + pallet_depth / 2.0
	var oriented := _current_item_oriented_size()
	var pallet_max_x := maxf(0.0, pallet_width - float(oriented.x))
	var pallet_max_y := maxf(0.0, pallet_depth - float(oriented.y))
	var low_x := 0
	var high_x := maxi(0, int(floor(pallet_max_x / 10.0)) * 10)
	var low_y := 0
	var high_y := maxi(0, int(floor(pallet_max_y / 10.0)) * 10)
	var grid_x: int = clampi(int(round(engine_x / 10.0)) * 10, low_x, high_x)
	var grid_y: int = clampi(int(round(engine_y / 10.0)) * 10, low_y, high_y)
	var snapped_z: int = int(round(float(best_surface.get("top_mm", 0.0)) / 10.0)) * 10
	var chosen_x := grid_x
	var chosen_y := grid_y

	var orientation_idx := _game_orientation_select.selected
	if orientation_idx >= 0 and _game_current_index >= 0 and _game_current_index < _game_items.size():
		var guides_x: Dictionary = {0: true, int(round(pallet_width)): true}
		var guides_y: Dictionary = {0: true, int(round(pallet_depth)): true}
		for raw_pl in _game_placements:
			if typeof(raw_pl) != TYPE_DICTIONARY:
				continue
			var pl: Dictionary = raw_pl
			if str(pl.get("palletId", "")) != pallet_id:
				continue
			var other_item := _game_item_by_id(str(pl.get("itemId", "")))
			if other_item.is_empty():
				continue
			var other_box := _game_box_for_placement(pl, other_item)
			guides_x[int(other_box["min_x"])] = true
			guides_x[int(other_box["max_x"])] = true
			guides_y[int(other_box["min_y"])] = true
			guides_y[int(other_box["max_y"])] = true
		var options_x := _game_magnet_options(grid_x, oriented.x, guides_x.keys(), low_x, high_x)
		var options_y := _game_magnet_options(grid_y, oriented.y, guides_y.keys(), low_y, high_y)
		if not options_x.is_empty() or not options_y.is_empty():
			var item: Dictionary = _game_items[_game_current_index]
			var orientation_name := str(_game_orientation_select.get_item_metadata(orientation_idx))
			var all_x: Array = [{"origin": grid_x, "distance": 0}]
			all_x.append_array(options_x)
			var all_y: Array = [{"origin": grid_y, "distance": 0}]
			all_y.append_array(options_y)
			var found_both := false
			var best_both_total := 1000000
			var both_x := grid_x
			var both_y := grid_y
			var found_single := false
			var best_single_total := 1000000
			var single_x := grid_x
			var single_y := grid_y
			for ox in all_x:
				for oy in all_y:
					var dx := int(ox["distance"])
					var dy := int(oy["distance"])
					if dx == 0 and dy == 0:
						continue
					var cx := int(ox["origin"])
					var cy := int(oy["origin"])
					var check := _evaluate_game_candidate({
						"itemId": str(item.get("id", "")),
						"palletId": pallet_id,
						"orientation": orientation_name,
						"origin": {"x": cx, "y": cy, "z": snapped_z},
					})
					if check.get("valid", false) != true:
						continue
					var total := dx + dy
					if dx > 0 and dy > 0:
						if total < best_both_total:
							best_both_total = total
							both_x = cx
							both_y = cy
							found_both = true
					elif total < best_single_total:
						best_single_total = total
						single_x = cx
						single_y = cy
						found_single = true
			if found_both:
				chosen_x = both_x
				chosen_y = both_y
			elif found_single:
				chosen_x = single_x
				chosen_y = single_y
			else:
				chosen_x = grid_x
				chosen_y = grid_y
	return {
		"pallet_id": pallet_id,
		"x": chosen_x,
		"y": chosen_y,
		"z": snapped_z,
	}

func _game_magnet_options(grid_value: int, item_extent: int, guides: Array, min_origin: int, max_origin: int) -> Array:
	var candidates: Array = []
	var seen: Dictionary = {}
	for guide_raw in guides:
		var guide := int(guide_raw)
		var origins: Array = [guide, guide - item_extent]
		for origin_raw in origins:
			var origin := int(origin_raw)
			if origin == grid_value:
				continue
			if origin < min_origin or origin > max_origin:
				continue
			if origin % 10 != 0:
				continue
			var distance := absi(origin - grid_value)
			if float(distance) > MAGNET_RADIUS_MM:
				continue
			if seen.has(origin):
				continue
			seen[origin] = true
			candidates.append({"origin": origin, "distance": distance})
	for i in range(1, candidates.size()):
		var current = candidates[i]
		var j := i - 1
		while j >= 0 and int(candidates[j]["distance"]) > int(current["distance"]):
			candidates[j + 1] = candidates[j]
			j -= 1
		candidates[j + 1] = current
	if candidates.size() > 2:
		candidates.resize(2)
	return candidates

func _game_item_by_id(item_id: String) -> Dictionary:
	var raw = _game_items_by_id.get(item_id, null)
	if typeof(raw) == TYPE_DICTIONARY:
		return raw
	return {}

func _has_game_tag(item: Dictionary, tag: String) -> bool:
	var tags = item.get("tags", null)
	return typeof(tags) == TYPE_DICTIONARY and tags.has(tag)

func _game_box_for_placement(placement: Dictionary, item: Dictionary) -> Dictionary:
	var orientation := str(placement.get("orientation", "WDH"))
	var oriented := _apply_orientation(orientation, item)
	var origin_raw = placement.get("origin", null)
	var ox := 0
	var oy := 0
	var oz := 0
	if typeof(origin_raw) == TYPE_DICTIONARY:
		var origin: Dictionary = origin_raw
		ox = int(round(float(origin.get("x", 0))))
		oy = int(round(float(origin.get("y", 0))))
		oz = int(round(float(origin.get("z", 0))))
	return {
		"min_x": ox,
		"min_y": oy,
		"min_z": oz,
		"max_x": ox + oriented.x,
		"max_y": oy + oriented.y,
		"max_z": oz + oriented.z,
	}

func _game_boxes_overlap(a: Dictionary, b: Dictionary) -> bool:
	var overlap_x := mini(int(a["max_x"]), int(b["max_x"])) - maxi(int(a["min_x"]), int(b["min_x"]))
	var overlap_y := mini(int(a["max_y"]), int(b["max_y"])) - maxi(int(a["min_y"]), int(b["min_y"]))
	var overlap_z := mini(int(a["max_z"]), int(b["max_z"])) - maxi(int(a["min_z"]), int(b["min_z"]))
	return overlap_x > 0 and overlap_y > 0 and overlap_z > 0

func _game_has_direct_top_overlap(base_box: Dictionary, support_box: Dictionary) -> bool:
	if int(support_box["max_z"]) != int(base_box["min_z"]):
		return false
	var overlap_x := mini(int(base_box["max_x"]), int(support_box["max_x"])) - maxi(int(base_box["min_x"]), int(support_box["min_x"]))
	var overlap_y := mini(int(base_box["max_y"]), int(support_box["max_y"])) - maxi(int(base_box["min_y"]), int(support_box["min_y"]))
	return overlap_x > 0 and overlap_y > 0

func _game_add_support_rect(rects: Array, base_box: Dictionary, min_x: int, max_x: int, min_y: int, max_y: int) -> void:
	var x1 := maxi(int(base_box["min_x"]), min_x)
	var x2 := mini(int(base_box["max_x"]), max_x)
	var y1 := maxi(int(base_box["min_y"]), min_y)
	var y2 := mini(int(base_box["max_y"]), max_y)
	if x1 < x2 and y1 < y2:
		rects.append([x1, x2, y1, y2])

func _game_union_area(rects: Array) -> int:
	if rects.is_empty():
		return 0
	var xs: Array = []
	for r in rects:
		xs.append(int(r[0]))
		xs.append(int(r[1]))
	xs.sort()
	var area := 0
	for i in range(xs.size() - 1):
		var x1 := int(xs[i])
		var x2 := int(xs[i + 1])
		if x2 <= x1:
			continue
		var intervals: Array = []
		for r in rects:
			if int(r[0]) <= x1 and x2 <= int(r[1]):
				var y1 := int(r[2])
				var y2 := int(r[3])
				var inserted := false
				var pos := 0
				while pos < intervals.size():
					var iv: Vector2i = intervals[pos]
					if y1 < iv.x or (y1 == iv.x and y2 < iv.y):
						intervals.insert(pos, Vector2i(y1, y2))
						inserted = true
						break
					pos += 1
				if not inserted:
					intervals.append(Vector2i(y1, y2))
		if intervals.is_empty():
			continue
		var covered_y := 0
		var first_iv: Vector2i = intervals[0]
		var current_start := first_iv.x
		var current_end := first_iv.y
		for k in range(1, intervals.size()):
			var iv: Vector2i = intervals[k]
			if iv.x > current_end:
				covered_y += current_end - current_start
				current_start = iv.x
				current_end = iv.y
			elif iv.y > current_end:
				current_end = iv.y
		covered_y += current_end - current_start
		area += covered_y * (x2 - x1)
	return area

func _game_support_area(candidate_box: Dictionary, pallet: Dictionary, placed: Array) -> int:
	var rects: Array = []
	var base_min_z := int(candidate_box["min_z"])
	if base_min_z == 0:
		_game_add_support_rect(rects, candidate_box, 0, int(pallet.get("width", 0)), 0, int(pallet.get("depth", 0)))
	for entry in placed:
		var other_box: Dictionary = entry["box"]
		if int(other_box["max_z"]) == base_min_z:
			_game_add_support_rect(
				rects,
				candidate_box,
				int(other_box["min_x"]),
				int(other_box["max_x"]),
				int(other_box["min_y"]),
				int(other_box["max_y"]))
	return _game_union_area(rects)

func _evaluate_game_candidate(candidate: Dictionary) -> Dictionary:
	var item_id := str(candidate.get("itemId", ""))
	var pallet_id := str(candidate.get("palletId", ""))
	var orientation := str(candidate.get("orientation", ""))
	var item := _game_item_by_id(item_id)
	if item.is_empty():
		return {"valid": false, "reason": "UnknownItem"}
	var pallet: Dictionary = {}
	for raw_p in _game_pallets:
		if typeof(raw_p) != TYPE_DICTIONARY:
			continue
		var p: Dictionary = raw_p
		if str(p.get("id", "")) == pallet_id:
			pallet = p
			break
	if pallet.is_empty():
		return {"valid": false, "reason": "UnknownPallet"}
	var allowed = item.get("allowedOrientations", null)
	if typeof(allowed) != TYPE_ARRAY or not allowed.has(orientation):
		return {"valid": false, "reason": "OrientationNotAllowed"}
	if _has_game_tag(item, "fragile") and orientation != "WDH" and orientation != "DWH":
		return {"valid": false, "reason": "OrientationNotUpright"}

	var candidate_box := _game_box_for_placement(candidate, item)
	var pallet_width := int(pallet.get("width", 0))
	var pallet_depth := int(pallet.get("depth", 0))
	var max_height := int(pallet.get("maxHeight", 0))
	if int(candidate_box["min_z"]) < 0:
		return {"valid": false, "reason": "BelowPalletBase"}
	var overhang := 0
	overhang = maxi(overhang, maxi(0, -int(candidate_box["min_x"])))
	overhang = maxi(overhang, maxi(0, int(candidate_box["max_x"]) - pallet_width))
	overhang = maxi(overhang, maxi(0, -int(candidate_box["min_y"])))
	overhang = maxi(overhang, maxi(0, int(candidate_box["max_y"]) - pallet_depth))
	if overhang > int(_game_settings.get("overhangToleranceMm", 0)):
		return {"valid": false, "reason": "HorizontalBoundsExceeded"}
	if int(candidate_box["max_z"]) - max_height > int(_game_settings.get("heightToleranceMm", 0)):
		return {"valid": false, "reason": "HeightExceeded"}

	var placed: Array = []
	for raw_pl in _game_placements:
		if typeof(raw_pl) != TYPE_DICTIONARY:
			continue
		var pl: Dictionary = raw_pl
		if str(pl.get("palletId", "")) != pallet_id:
			continue
		if str(pl.get("itemId", "")) == item_id:
			continue
		var other_item := _game_item_by_id(str(pl.get("itemId", "")))
		if other_item.is_empty():
			continue
		placed.append({
			"item": other_item,
			"box": _game_box_for_placement(pl, other_item),
		})
	for entry in placed:
		var other_box: Dictionary = entry["box"]
		if _game_boxes_overlap(candidate_box, other_box):
			return {"valid": false, "reason": "Overlap"}
	if _has_game_tag(item, "water"):
		for entry in placed:
			var other_item: Dictionary = entry["item"]
			if _has_game_tag(other_item, "water") and _game_has_direct_top_overlap(candidate_box, entry["box"]):
				return {"valid": false, "reason": "StackOnSameTag"}
	for entry in placed:
		var other_item: Dictionary = entry["item"]
		if _has_game_tag(other_item, "food") and _game_has_direct_top_overlap(candidate_box, entry["box"]):
			return {"valid": false, "reason": "StackOnTaggedItem"}

	var base_area := (int(candidate_box["max_x"]) - int(candidate_box["min_x"])) * (int(candidate_box["max_y"]) - int(candidate_box["min_y"]))
	var supported_area := _game_support_area(candidate_box, pallet, placed)
	var threshold := maxf(
		0.0,
		float(_game_settings.get("minSupportRatio", 1.0)) - float(_game_settings.get("supportTolerance", 0.0)))
	if base_area > 0 and float(supported_area) < threshold * float(base_area) - 0.0001:
		return {"valid": false, "reason": "SupportBelowThreshold"}
	return {"valid": true, "reason": ""}

func _game_reason_text(reason: String) -> String:
	match reason:
		"Overlap":
			return "пересечение с коробкой"
		"SupportBelowThreshold":
			return "недостаточно опоры"
		"HorizontalBoundsExceeded":
			return "выход за границы палеты"
		"HeightExceeded":
			return "выше допустимой высоты"
		"BelowPalletBase":
			return "ниже основания палеты"
		"StackOnTaggedItem":
			return "на еду ставить нельзя"
		"StackOnSameTag":
			return "воду на воду ставить нельзя"
		"OrientationNotUpright":
			return "хрупкий товар — только upright"
		"OrientationNotAllowed":
			return "ориентация не разрешена"
		"UnknownPallet":
			return "палета не найдена"
		"UnknownItem":
			return "товар не найден"
		_:
			return "позиция недопустима"

func _game_reason_short(reason: String) -> String:
	var text := ""
	match reason:
		"Overlap":
			text = "пересечение"
		"SupportBelowThreshold":
			text = "мало опоры"
		"HorizontalBoundsExceeded":
			text = "за границей палеты"
		"HeightExceeded":
			text = "слишком высоко"
		"BelowPalletBase":
			text = "ниже основания"
		"StackOnTaggedItem":
			text = "на еду нельзя"
		"StackOnSameTag":
			text = "вода на воду"
		"OrientationNotUpright":
			text = "только upright"
		"OrientationNotAllowed":
			text = "ориентация запрещена"
		"UnknownPallet":
			text = "нет палеты"
		"UnknownItem":
			text = "нет товара"
		_:
			text = "нельзя поставить"
	if text == "":
		return ""
	return text.substr(0, 1).to_upper() + text.substr(1)

func _update_game_preview() -> void:
	if not _game_active or _game_waiting or _game_current_index >= _game_items.size():
		_hide_game_ghost()
		return
	var pallet_idx := _game_pallet_select.selected
	var orientation_idx := _game_orientation_select.selected
	if pallet_idx < 0 or orientation_idx < 0:
		_hide_game_ghost()
		return
	var pallet_id := str(_game_pallet_select.get_item_metadata(pallet_idx))
	var info_raw = _pallet_render_info.get(pallet_id, null)
	if typeof(info_raw) != TYPE_DICTIONARY:
		_hide_game_ghost()
		return
	var info: Dictionary = info_raw
	var oriented := _current_item_oriented_size()
	if oriented.x <= 0 or oriented.y <= 0 or oriented.z <= 0:
		_hide_game_ghost()
		return
	var node_x := float(info.get("node_x", 0.0))
	var pallet_width := float(info.get("width", 0.0))
	var pallet_depth := float(info.get("depth", 0.0))
	var x := int(round(_game_x_spin.value))
	var y := int(round(_game_y_spin.value))
	var z := int(round(_game_z_spin.value))
	var item: Dictionary = _game_items[_game_current_index]
	var orientation_name := str(_game_orientation_select.get_item_metadata(orientation_idx))
	var validity := _evaluate_game_candidate({
		"itemId": str(item.get("id", "")),
		"palletId": pallet_id,
		"orientation": orientation_name,
		"origin": {"x": x, "y": y, "z": z},
	})
	var reason := ""
	if validity.get("valid", false) != true:
		reason = str(validity.get("reason", ""))
	var reason_changed := _game_preview_reason != reason
	_game_preview_reason = reason
	if _game_ghost_material != null:
		if reason == "":
			_game_ghost_material.albedo_color = Color(0.25, 0.90, 0.50, 0.45)
		else:
			_game_ghost_material.albedo_color = Color(0.95, 0.28, 0.24, 0.45)
	var ghost_box := _game_ghost.mesh as BoxMesh
	if ghost_box != null:
		ghost_box.size = Vector3(
			maxf(0.001, float(oriented.x) * MM - 0.004),
			maxf(0.001, float(oriented.z) * MM - 0.004),
			maxf(0.001, float(oriented.y) * MM - 0.004))
	_game_ghost.position = Vector3(
		node_x + (float(x) + float(oriented.x) / 2.0 - pallet_width / 2.0) * MM,
		(float(z) + float(oriented.z) / 2.0) * MM,
		(float(y) + float(oriented.y) / 2.0 - pallet_depth / 2.0) * MM)
	_game_ghost.visible = true
	if _game_reason_label != null:
		if reason == "":
			_game_reason_label.visible = false
			_game_reason_label.text = ""
		else:
			_game_reason_label.text = _game_reason_short(reason)
			_game_reason_label.position = _game_ghost.position + Vector3(
				0.0,
				float(oriented.z) * MM / 2.0 + 0.12,
				0.0)
			_game_reason_label.visible = true
	if reason_changed and _game_active and not _game_waiting:
		_update_game_report()

func _hide_game_ghost() -> void:
	if _game_ghost != null:
		_game_ghost.visible = false
	if _game_reason_label != null:
		_game_reason_label.visible = false
		_game_reason_label.text = ""
	_game_preview_reason = ""

func _push_game_history() -> void:
	_game_history.append({
		"placements": _game_placements.duplicate(true),
		"unplaced": _game_unplaced.duplicate(),
		"current_index": _game_current_index,
		"skipped_volume": _game_skipped_volume,
	})

func _on_game_undo_pressed() -> void:
	if not _game_active or _game_waiting or _game_history.is_empty():
		return
	var snapshot_raw = _game_history.pop_back()
	if typeof(snapshot_raw) != TYPE_DICTIONARY:
		return
	var snapshot: Dictionary = snapshot_raw
	var placements_raw = snapshot.get("placements", [])
	var unplaced_raw = snapshot.get("unplaced", [])
	if typeof(placements_raw) == TYPE_ARRAY:
		_game_placements = placements_raw
	if typeof(unplaced_raw) == TYPE_ARRAY:
		_game_unplaced = unplaced_raw
	_game_current_index = int(snapshot.get("current_index", 0))
	_game_skipped_volume = int(snapshot.get("skipped_volume", 0))
	_game_message = "Последний ход отменён."
	_game_pending_candidate = {}
	var layout_json := _game_layout_json(_game_placements)
	_send_game_evaluation(layout_json, "game_undo")

func _handle_game_start_response(response: Dictionary) -> void:
	_game_waiting = false
	_game_timer_started = true
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_message = "Ошибка запуска игры: %s" % msg
		_set_game_move_enabled(true)
		_update_game_report()
		return
	_last_result = response
	_render_response(response)
	_prepare_current_game_item()

func _handle_game_undo_response(response: Dictionary) -> void:
	_game_waiting = false
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_message = "Ошибка отмены хода: %s" % msg
		_set_game_move_enabled(true)
		_update_game_report()
		return
	_last_result = response
	_render_response(response)
	_prepare_current_game_item()

func _game_layout_json(placements: Array) -> String:
	var placed_ids := {}
	for p in placements:
		if typeof(p) == TYPE_DICTIONARY:
			var placement_dict: Dictionary = p
			placed_ids[str(placement_dict.get("itemId", ""))] = true
	var unplaced: Array = []
	for it in _game_items:
		var item: Dictionary = it
		var item_id := str(item.get("id", ""))
		if not placed_ids.has(item_id):
			unplaced.append(item_id)
	return JSON.stringify({"placements": placements, "unplaced": unplaced})

func _send_game_evaluation(layout_json: String, action: String) -> void:
	var host_path := _resolve_host_path()
	if host_path == "":
		_game_waiting = false
		_game_message = "Не найден хост Compacty."
		_set_game_move_enabled(true)
		_update_game_report()
		return
	_pending_action = action
	_game_waiting = true
	_set_game_move_enabled(false)
	if _game_active:
		_update_game_report()
	var ok: bool = _client.evaluate_layout(_game_request_text, layout_json, host_path, 30.0)
	if not ok:
		_game_waiting = false
		_game_message = "Не удалось запустить проверку хода."
		_set_game_move_enabled(true)
		_update_game_report()

func _handle_game_move_response(response: Dictionary) -> void:
	_game_waiting = false
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_message = "Ошибка хоста: %s" % msg
		_game_pending_candidate = {}
		_set_game_move_enabled(true)
		_update_game_report()
		return

	var violations: Array = []
	var eval = response.get("evaluation", null)
	if typeof(eval) == TYPE_DICTIONARY:
		var eval_dict: Dictionary = eval
		var violations_raw = eval_dict.get("violations", [])
		if typeof(violations_raw) == TYPE_ARRAY:
			violations = violations_raw
	if not violations.is_empty():
		_game_message = "Ход отклонён: " + _format_game_violations(violations)
		_game_pending_candidate = {}
		_set_game_move_enabled(true)
		_update_game_report()
		return

	var candidate: Dictionary = _game_pending_candidate
	_push_game_history()
	_game_placements.append(candidate)
	_game_pending_candidate = {}
	_game_message = ""
	_game_current_index += 1
	_last_result = response
	_render_response(response)
	_game_finished = false
	if _game_current_index >= _game_items.size():
		_finish_game()
	else:
		_prepare_current_game_item()

func _format_game_violations(violations: Array) -> String:
	var parts: Array[String] = []
	for v in violations:
		if parts.size() >= 2:
			break
		if typeof(v) == TYPE_DICTIONARY:
			var violation: Dictionary = v
			var code := str(violation.get("code", ""))
			var message := str(violation.get("message", ""))
			if message.length() > 90:
				message = message.substr(0, 87) + "..."
			if message != "":
				parts.append("%s: %s" % [code, message] if code != "" else message)
			elif code != "":
				parts.append(code)
	if violations.size() > parts.size():
		parts.append("и ещё %d" % (violations.size() - parts.size()))
	return "; ".join(parts) if not parts.is_empty() else "нарушены правила укладки."

func _finish_game() -> void:
	if not _game_active:
		return
	_game_active = false
	_game_waiting = true
	_game_timer_started = false
	_game_final_elapsed_ms = int(round(_game_elapsed_sec * 1000.0))
	_game_message = ""
	_game_move_row.visible = false
	_click_candidate = false
	_set_game_move_enabled(false)
	_status_label.text = "Подсчёт результата..."
	var layout_json := _game_layout_json(_game_placements)
	_send_game_evaluation(layout_json, "game_finish")

func _handle_game_finish_response(response: Dictionary) -> void:
	_game_waiting = false
	_game_pending_candidate = {}
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_message = "Ошибка подсчёта результата: %s" % msg
		_game_result_text = "[b]Ошибка[/b]\n" + _escape_bb(_game_message)
		_restore_auto_controls_after_game()
		_status_label.text = _game_result_text
		return

	_last_result = response
	_render_response(response)
	var eval_raw = response.get("evaluation", null)
	var eval: Dictionary = eval_raw if typeof(eval_raw) == TYPE_DICTIONARY else {}
	var score := _compute_game_score(eval, _game_final_elapsed_ms)
	var is_new_record := _save_game_record(_active_preset_label, score, eval, _game_final_elapsed_ms)
	_game_record_text = _record_text_for(_active_preset_label)
	_game_finish_score = score
	_game_manual_response_text = _client.last_response_text
	_game_finish_report = _build_game_finish_report(eval, score, is_new_record)
	_game_auto_summary = ""
	_game_compare_summary = ""
	_game_finished = true
	_game_active = false
	_restore_auto_controls_after_game()
	_refresh_game_finish_status()
	_launch_game_auto_compare()

func _restore_auto_controls_after_game() -> void:
	_hide_game_ghost()
	_game_timer_started = false
	_click_candidate = false
	_dragging = false
	_game_move_row.visible = false
	_selector_row.visible = true
	_picking_row.visible = true
	_game_start_button.text = "▶ Играть снова"
	_game_start_button.disabled = false
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false
	_open_button.disabled = false
	_cancel_button.disabled = false
	_save_button.disabled = _response_text_for_save() == ""

func _response_text_for_save() -> String:
	if _game_finished and _game_manual_response_text != "":
		return _game_manual_response_text
	return _client.last_response_text

func _refresh_game_finish_status() -> void:
	if not _game_finished or _game_finish_report == "":
		return
	var lines: Array[String] = [_game_finish_report]
	if _game_auto_summary != "":
		lines.append(_game_auto_summary)
	if _game_compare_summary != "":
		lines.append(_game_compare_summary)
	_game_result_text = "\n".join(lines)
	_status_label.text = _game_result_text

func _show_auto_or_finish_report() -> void:
	if _game_finished and _game_finish_report != "":
		_refresh_game_finish_status()
	else:
		_status_label.text = _build_report(_last_result)

func _launch_game_auto_compare() -> void:
	_game_auto_summary = "Авторасчёт: считаю..."
	_game_compare_summary = ""
	_refresh_game_finish_status()
	var host_path := _resolve_host_path()
	if host_path == "":
		_game_auto_summary = "Авторасчёт: недоступен (хост не найден)"
		_refresh_game_finish_status()
		return
	_pending_action = "game_compare"
	_game_compare_started_ms = Time.get_ticks_msec()
	_solve_button.disabled = true
	_preset_select.disabled = true
	_optimizer_select.disabled = true
	_open_button.disabled = true
	_cancel_button.disabled = true
	_game_start_button.disabled = true
	var ok: bool = _client.solve(_game_request_text, host_path, 15.0, _game_optimizer_spec)
	if not ok and _pending_action == "game_compare":
		_pending_action = "auto"
		_game_auto_summary = "Авторасчёт: ошибка запуска"
		_restore_auto_controls_after_game()
		_refresh_game_finish_status()

func _handle_game_compare_response(response: Dictionary) -> void:
	var elapsed_ms := maxi(0, Time.get_ticks_msec() - _game_compare_started_ms)
	_restore_auto_controls_after_game()
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_auto_summary = "Авторасчёт: ошибка — %s" % _escape_bb(msg)
		_game_compare_summary = ""
		_refresh_game_finish_status()
		return
	var eval_raw = response.get("evaluation", null)
	var eval: Dictionary = eval_raw if typeof(eval_raw) == TYPE_DICTIONARY else {}
	var auto_score := _compute_game_score(eval, elapsed_ms)
	var status := str(eval.get("status", ""))
	var placed := int(eval.get("placedCount", 0))
	var total := int(eval.get("totalItemCount", 0))
	_game_auto_summary = "Авторасчёт [%s]: %d очков · %s · %d/%d" % [
		_escape_bb(_game_compare_label),
		auto_score,
		_escape_bb(status),
		placed,
		total,
	]
	var diff: int = _game_finish_score - auto_score
	if diff > 0:
		_game_compare_summary = "Разница: +%d — ручная укладка лучше авторасчёта" % diff
	elif diff < 0:
		_game_compare_summary = "Разница: %d — авторасчёт лучше на %d" % [diff, -diff]
	else:
		_game_compare_summary = "Разница: 0 — ничья с авторасчётом"
	_refresh_game_finish_status()

func _update_game_report() -> void:
	if not _game_active:
		return
	var lines: Array[String] = []
	lines.append("[b]Ручная укладка[/b] · товар %d / %d" % [
		mini(_game_current_index + 1, _game_items.size()),
		_game_items.size(),
	])
	if _game_current_index < _game_items.size():
		var item: Dictionary = _game_items[_game_current_index]
		var pallet_id := ""
		var pallet_idx := _game_pallet_select.selected
		if pallet_idx >= 0 and pallet_idx < _game_pallets.size():
			var pallet: Dictionary = _game_pallets[pallet_idx]
			pallet_id = " · " + _escape_bb(str(pallet["id"]))
		lines.append("%s · %d×%d×%d мм%s" % [
			_escape_bb(str(item["id"])),
			int(item["width"]),
			int(item["depth"]),
			int(item["height"]),
			pallet_id,
		])
	lines.append("Время: %.1f с · размещено: %d · пропуск: %s" % [
		_game_elapsed_sec,
		_game_placements.size(),
		_game_skip_progress_text(),
	])
	if _game_record_text != "" and _game_record_text != "нет":
		lines.append("Рекорд: %s" % _escape_bb(_game_record_text))
	if _game_waiting:
		lines.append("[i]Проверка...[/i]")
	if _game_preview_reason != "" and not _game_waiting:
		lines.append("[color=#ff9e80]Нельзя: %s[/color]" % _escape_bb(_game_reason_text(_game_preview_reason)))
	if _game_message != "":
		lines.append("[color=#ff9e80]%s[/color]" % _escape_bb(_game_message))
	_status_label.text = "\n".join(lines)

func _compute_game_score(eval: Dictionary, elapsed_ms: int) -> int:
	var placed := int(eval.get("placedCount", 0))
	var gates_passed: bool = eval.get("withinToleranceGates", false) == true
	var status := str(eval.get("status", ""))
	var score := placed * 100
	if gates_passed:
		score += placed * 25
	if status == "Solved":
		score += 500
	var over_ms: int = maxi(0, elapsed_ms - 2000)
	var penalty: int = int(floor(float(over_ms) / 100.0))
	score -= penalty
	if score < 0:
		score = 0
	return score

func _build_game_finish_report(
	eval: Dictionary,
	score: int,
	is_new_record: bool) -> String:
	var lines: Array[String] = []
	lines.append("[b]Игра завершена[/b] · очки: %d" % score)
	var status := str(eval.get("status", ""))
	var victory := "да (Solved)" if status == "Solved" else "нет (%s)" % _escape_bb(status)
	lines.append("Победа: %s" % victory)
	var gates_text := "пройдены" if eval.get("withinToleranceGates", false) == true else "не пройдены"
	lines.append("Время: %.2f с · размещено: %d / %d · ворота: %s" % [
		float(_game_final_elapsed_ms) / 1000.0,
		int(eval.get("placedCount", 0)),
		int(eval.get("totalItemCount", 0)),
		gates_text,
	])
	var record_suffix := " — новый рекорд!" if is_new_record else ""
	lines.append("Рекорд: %s%s" % [
		_escape_bb(_record_text_for(_active_preset_label)),
		record_suffix,
	])
	return "\n".join(lines)

func _load_game_records() -> void:
	if not FileAccess.file_exists(RECORD_PATH):
		return
	var text := FileAccess.get_file_as_string(RECORD_PATH)
	if text.strip_edges() == "":
		return
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		return
	var root: Dictionary = parsed
	var records = root.get("records", null)
	if typeof(records) == TYPE_DICTIONARY:
		_game_records = records

func _write_game_records() -> void:
	var file := FileAccess.open(RECORD_PATH, FileAccess.WRITE)
	if file == null:
		return
	file.store_string(JSON.stringify({"records": _game_records}, "\t"))
	file.close()

func _record_text_for(label: String) -> String:
	if not _game_records.has(label):
		return "нет"
	var raw = _game_records[label]
	if typeof(raw) != TYPE_DICTIONARY:
		return "нет"
	var record: Dictionary = raw
	return "%d очков (%s, %d/%d, %.1f с)" % [
		int(record.get("score", 0)),
		_escape_bb(str(record.get("status", ""))),
		int(record.get("placedCount", 0)),
		int(record.get("totalItemCount", 0)),
		float(record.get("elapsedMs", 0)) / 1000.0,
	]

func _save_game_record(label: String, score: int, eval: Dictionary, elapsed_ms: int) -> bool:
	var previous := -1
	if _game_records.has(label):
		var raw = _game_records[label]
		if typeof(raw) == TYPE_DICTIONARY:
			var record: Dictionary = raw
			previous = int(record.get("score", -1))
	if score <= previous:
		return false
	_game_records[label] = {
		"score": score,
		"status": str(eval.get("status", "")),
		"placedCount": int(eval.get("placedCount", 0)),
		"totalItemCount": int(eval.get("totalItemCount", 0)),
		"elapsedMs": elapsed_ms,
		"date": Time.get_datetime_string_from_system(),
	}
	_write_game_records()
	return true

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
	if _response_text_for_save() == "":
		_file_message.text = "Нет ответа для сохранения."
		return
	_save_dialog.popup_centered_ratio(0.75)

func _on_save_file_selected(path: String) -> void:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		_file_message.text = "Не удалось сохранить файл: %s" % path
		return
	file.store_string(_response_text_for_save())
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
	var action := _pending_action
	_pending_action = "auto"
	if action == "game_start":
		_handle_game_start_response(response)
		return
	if action == "game_undo":
		_handle_game_undo_response(response)
		return
	if action == "game_move":
		_handle_game_move_response(response)
		return
	if action == "game_finish":
		_handle_game_finish_response(response)
		return
	if action == "game_compare":
		_handle_game_compare_response(response)
		return
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false
	_open_button.disabled = false
	_save_button.disabled = _response_text_for_save() == ""
	_last_result = response
	_render_response(response)
	_maybe_autotest(true)

func _on_solve_failed(message: String) -> void:
	var action := _pending_action
	_pending_action = "auto"
	if action == "game_start":
		_game_waiting = false
		_game_timer_started = true
		_game_message = "Ошибка запуска игры: %s" % message
		_set_game_move_enabled(true)
		_update_game_report()
		return
	if action == "game_undo":
		_game_waiting = false
		_game_message = "Ошибка отмены хода: %s" % message
		_set_game_move_enabled(true)
		_update_game_report()
		return
	if action == "game_move":
		_game_waiting = false
		_game_message = "Ошибка хоста: %s" % message
		_game_pending_candidate = {}
		_set_game_move_enabled(true)
		_update_game_report()
		return
	if action == "game_finish":
		_game_waiting = false
		_game_message = "Ошибка подсчёта: %s" % message
		_game_result_text = "[b]Ошибка[/b]\n" + _escape_bb(message)
		_restore_auto_controls_after_game()
		_status_label.text = _game_result_text
		return
	if action == "game_compare":
		_restore_auto_controls_after_game()
		_game_auto_summary = "Авторасчёт: ошибка — %s" % _escape_bb(message)
		_game_compare_summary = ""
		_refresh_game_finish_status()
		return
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
	_hide_game_ghost()
	for child in _root_3d.get_children():
		child.queue_free()
	_item_nodes.clear()
	_picking_chunks = []
	_pick_surfaces = []
	_pallet_render_info = {}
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
		_show_auto_or_finish_report()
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
	_show_auto_or_finish_report()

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
		var node_x := (cursor_x_mm + pw / 2.0) * MM
		pallet_node.position = Vector3(node_x, 0, 0)
		_root_3d.add_child(pallet_node)
		_pallet_render_info[pallet_id] = {
			"node_x": node_x,
			"width": pw,
			"depth": pd,
		}
		_pick_surfaces.append({
			"pallet_id": pallet_id,
			"min_x": node_x - pw / 2.0 * MM,
			"max_x": node_x + pw / 2.0 * MM,
			"min_z": -pd / 2.0 * MM,
			"max_z": pd / 2.0 * MM,
			"world_y": 0.0,
			"top_mm": 0,
			"node_x": node_x,
			"width": pw,
			"depth": pd,
		})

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
			var placement_dict: Dictionary = pl
			var origin_raw = placement_dict.get("origin", {})
			var size_raw = placement_dict.get("size", {})
			if typeof(origin_raw) == TYPE_DICTIONARY and typeof(size_raw) == TYPE_DICTIONARY:
				var origin: Dictionary = origin_raw
				var size: Dictionary = size_raw
				var ox := float(origin.get("x", 0))
				var oy := float(origin.get("y", 0))
				var oz := float(origin.get("z", 0))
				var sx := float(size.get("width", 0))
				var sy := float(size.get("depth", 0))
				var sz := float(size.get("height", 0))
				_pick_surfaces.append({
					"pallet_id": pallet_id,
					"is_box": true,
					"min_x": node_x + (ox - pw / 2.0) * MM,
					"max_x": node_x + (ox + sx - pw / 2.0) * MM,
					"min_y": oz * MM,
					"max_y": (oz + sz) * MM,
					"min_z": (oy - pd / 2.0) * MM,
					"max_z": (oy + sy - pd / 2.0) * MM,
					"world_y": (oz + sz) * MM,
					"top_mm": oz + sz,
					"node_x": node_x,
					"width": pw,
					"depth": pd,
				})

		cursor_x_mm += pw + PALLET_GAP_MM

	_setup_picking_controls(response)
	_status_label.text = _build_report(response)
	if _game_active:
		_update_game_preview()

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
			if _game_active:
				if mb.pressed:
					_dragging = true
					_dragged_distance = 0.0
					_click_candidate = true
				else:
					var place_click := _click_candidate and _game_active and not _game_waiting and _dragged_distance < 8.0
					_dragging = false
					_click_candidate = false
					_dragged_distance = 0.0
					if place_click:
						_on_scene_clicked(mb.position)
			else:
				_dragging = mb.pressed
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_orbit_distance = max(1.5, _orbit_distance - 0.3)
			_update_camera()
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_orbit_distance = min(12.0, _orbit_distance + 0.3)
			_update_camera()
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		if _dragging:
			if _game_active:
				_dragged_distance += mm.relative.length()
			_orbit_yaw -= mm.relative.x * 0.005
			_orbit_pitch = clamp(_orbit_pitch + mm.relative.y * 0.005, -0.2, 1.2)
			_auto_rotate = false
			_update_camera()
		elif _game_active and not _game_waiting:
			_update_game_hover(mm.position)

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
	if _game_active and _game_timer_started:
		_game_elapsed_sec += delta
		var tenth := int(_game_elapsed_sec * 10.0)
		if tenth != _game_last_timer_tenth:
			_game_last_timer_tenth = tenth
			_update_game_report()
