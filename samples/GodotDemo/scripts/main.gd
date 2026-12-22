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
]

@onready var _client = CLIENT_SCRIPT.new()

var _camera: Camera3D
var _camera_pivot: Node3D
var _orbit_yaw := 0.7
var _orbit_pitch := 0.55
var _orbit_distance := 4.5
var _auto_rotate := true
var _dragging := false

var _root_3d: Node3D
var _status_label: RichTextLabel
var _preset_select: OptionButton
var _optimizer_select: OptionButton
var _solve_button: Button
var _cancel_button: Button
var _active_preset_label := ""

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

	var panel := PanelContainer.new()
	panel.position = Vector2(16, 16)
	panel.size = Vector2(560, 0)
	canvas.add_child(panel)

	var vbox := VBoxContainer.new()
	panel.add_child(vbox)

	_status_label = RichTextLabel.new()
	_status_label.bbcode_enabled = true
	_status_label.fit_content = true
	_status_label.scroll_active = false
	_status_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_status_label.custom_minimum_size = Vector2(520, 0)
	_status_label.text = "Запуск..."
	vbox.add_child(_status_label)

	var preset_row := HBoxContainer.new()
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

	var selector_row := HBoxContainer.new()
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

	var buttons := HBoxContainer.new()
	vbox.add_child(buttons)

	_solve_button = Button.new()
	_solve_button.text = "Пересчитать"
	_solve_button.pressed.connect(_run_solve)
	buttons.add_child(_solve_button)

	_cancel_button = Button.new()
	_cancel_button.text = "Отменить"
	_cancel_button.pressed.connect(_on_cancel_pressed)
	buttons.add_child(_cancel_button)

func _run_solve() -> void:
	_last_error = ""
	_last_result = {}
	_clear_layout()
	_status_label.text = "Расчёт..."
	_solve_button.disabled = true
	_preset_select.disabled = true
	_optimizer_select.disabled = true
	_active_preset_label = _selected_preset_label()

	var preset_path := _selected_preset_path()
	var request_text := FileAccess.get_file_as_string(preset_path)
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

func _on_preset_selected(_index: int) -> void:
	if not _client.is_running():
		_run_solve()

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
	if index < 0 or index >= PRESET_OPTIONS.size():
		return str(PRESET_OPTIONS[0]["label"])
	return str(PRESET_OPTIONS[index]["label"])

func _selected_optimizer_spec() -> String:
	var index := _optimizer_select.selected
	if index < 0 or index >= OPTIMIZER_OPTIONS.size():
		return str(OPTIMIZER_OPTIONS[0]["spec"])
	return str(OPTIMIZER_OPTIONS[index]["spec"])

func _on_cancel_pressed() -> void:
	_client.cancel()
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false

func _on_solve_succeeded(response: Dictionary) -> void:
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false
	_last_result = response
	_render_response(response)
	_maybe_autotest(true)

func _on_solve_failed(message: String) -> void:
	_solve_button.disabled = false
	_preset_select.disabled = false
	_optimizer_select.disabled = false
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
	for child in _root_3d.get_children():
		child.queue_free()

func _render_response(response: Dictionary) -> void:
	_clear_layout()
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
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
	mesh_instance.name = "Item_" + _sanitize_name(str(placement.get("itemId", "item")))
	parent.add_child(mesh_instance)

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
