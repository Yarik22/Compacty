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
const ORIENTATION_ORDER := ["WDH", "DWH", "WHD", "HWD", "DHW", "HDW"]
const RECORD_PATH := "user://compacty_game_records.json"
const MAGNET_RADIUS_MM := 25.0
const DIFF_POSITION_TOLERANCE_MM := 20
const DEFAULT_REQUEST_PATH := "res://data/sample_request.json"
const DEMO_RECORD_KEY := "demo"
const AUTO_COMPARE_SPEC := "beam:4"
const AUTO_COMPARE_LABEL := "Beam Search (4)"
const GHOST_MOVE_SPEED := 18.0
const GHOST_ROTATE_SPEED := 18.0

@onready var _client = CLIENT_SCRIPT.new()

var _camera: Camera3D
var _camera_pivot: Node3D
var _orbit_yaw := 0.7
var _orbit_pitch := 0.55
var _orbit_distance := 4.5
var _auto_rotate := true
var _dragging := false

var _root_3d: Node3D

var _hud_panel: PanelContainer
var _legend_panel: PanelContainer
var _finish_panel: PanelContainer
var _restart_confirm_panel: PanelContainer
var _restart_confirm_title_label: Label
var _restart_confirm_text_label: Label
var _restart_confirm_yes_button: Button
var _restart_confirm_no_button: Button
var _item_label: Label
var _time_label: Label
var _placed_label: Label
var _record_label: Label
var _message_label: Label
var _finish_title_label: Label
var _finish_compact_label: Label
var _finish_score_label: Label
var _finish_result_label: Label
var _finish_details_label: Label
var _finish_record_label: Label
var _finish_auto_label: Label
var _finish_diff_label: Label
var _layout_toggle_button: Button
var _diff_toggle_button: CheckButton
var _finish_collapse_button: Button
var _play_again_button: Button
var _finish_collapsed := false
var _finish_collapsed_auto := false
var _game_manual_layout_response: Dictionary = {}
var _game_auto_layout_response: Dictionary = {}
var _showing_auto_layout := false
var _layout_diff_manual_ids: Dictionary = {}
var _layout_diff_auto_ids: Dictionary = {}
var _diff_render_ids: Dictionary = {}
var _diff_highlight_enabled := true

var _game_ghost: MeshInstance3D
var _game_ghost_material: StandardMaterial3D
var _game_preview_valid := false
var _ghost_target_position := Vector3.ZERO
var _ghost_target_quaternion := Quaternion.IDENTITY
var _ghost_orientation_quat := Quaternion.IDENTITY
var _pick_surfaces: Array = []
var _pallet_render_info: Dictionary = {}
var _item_mesh_nodes: Dictionary = {}
var _item_mesh_materials: Dictionary = {}
var _removal_highlight_material: StandardMaterial3D
var _diff_highlight_material: StandardMaterial3D
var _highlighted_item_id := ""
var _rmb_down := false
var _last_mouse_pos := Vector2(-1.0, -1.0)
var _restart_confirm_open := false
var _dragged_distance := 0.0
var _click_candidate := false
var _game_timer_started := false
var _pending_action := ""
var _game_settings: Dictionary = {
	"minSupportRatio": 1.0,
	"supportTolerance": 0.0,
	"overhangToleranceMm": 0,
	"heightToleranceMm": 0,
}
var _game_items_by_id: Dictionary = {}
var _game_orientations: Array = []
var _game_orientation_index := 0
var _game_origin := Vector3i.ZERO
var _game_pallet_index := 0
var _game_active := false
var _game_waiting := false
var _game_finished := false
var _game_message := ""
var _game_request_text := ""
var _game_record_key := ""
var _game_records: Dictionary = {}
var _game_items: Array = []
var _game_types: Dictionary = {}
var _game_pallets: Array = []
var _game_placements: Array = []
var _game_current_index := 0
var _game_pending_replacement_id := ""
var _game_total_volume := 0
var _game_elapsed_sec := 0.0
var _game_final_elapsed_ms := 0
var _game_last_timer_tenth := -1
var _game_pending_candidate: Dictionary = {}
var _game_finish_score := 0
var _game_compare_started_ms := 0
var _autotest := false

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

	_removal_highlight_material = StandardMaterial3D.new()
	_removal_highlight_material.albedo_color = Color(1.0, 0.32, 0.18)
	_removal_highlight_material.roughness = 0.35
	_removal_highlight_material.emission_enabled = true
	_removal_highlight_material.emission = Color(1.0, 0.25, 0.10)
	_removal_highlight_material.emission_energy_multiplier = 0.45

	_diff_highlight_material = StandardMaterial3D.new()
	_diff_highlight_material.albedo_color = Color(1.0, 0.22, 0.72)
	_diff_highlight_material.roughness = 0.35
	_diff_highlight_material.emission_enabled = true
	_diff_highlight_material.emission = Color(0.95, 0.12, 0.60)
	_diff_highlight_material.emission_energy_multiplier = 0.55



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
	_game_pallet_index = 0

func _current_pallet_id() -> String:
	if _game_pallet_index >= 0 and _game_pallet_index < _game_pallets.size():
		var pallet: Dictionary = _game_pallets[_game_pallet_index]
		return str(pallet.get("id", ""))
	return ""

func _current_game_item_id() -> String:
	if _game_pending_replacement_id != "":
		return _game_pending_replacement_id
	if _game_current_index >= 0 and _game_current_index < _game_items.size():
		var item: Dictionary = _game_items[_game_current_index]
		return str(item.get("id", ""))
	return ""

func _current_game_item() -> Dictionary:
	var item_id := _current_game_item_id()
	if item_id == "":
		return {}
	return _game_item_by_id(item_id)

func _select_game_pallet(pallet_id: String) -> void:
	for i in _game_pallets.size():
		var pallet: Dictionary = _game_pallets[i]
		if str(pallet.get("id", "")) == pallet_id:
			_game_pallet_index = i
			return


func _on_scene_clicked(mouse_pos: Vector2) -> void:
	if not _game_active or _game_waiting or _restart_confirm_open:
		return
	_update_game_hover(mouse_pos)
	if _game_ghost.visible and _game_preview_valid:
		_on_game_place_pressed()

func _pick_placed_item_at(mouse_pos: Vector2) -> String:
	if _pick_surfaces.is_empty():
		return ""
	var camera := get_viewport().get_camera_3d()
	if camera == null:
		return ""
	var ray_origin := camera.project_ray_origin(mouse_pos)
	var ray_dir := camera.project_ray_normal(mouse_pos)
	var best_t := INF
	var best_item_id := ""
	for raw in _pick_surfaces:
		if typeof(raw) != TYPE_DICTIONARY:
			continue
		var surface: Dictionary = raw
		if not bool(surface.get("is_box", false)):
			continue
		var item_id := str(surface.get("item_id", ""))
		if item_id == "":
			continue
		var min_v := Vector3(
			float(surface.get("min_x", 0.0)),
			float(surface.get("min_y", 0.0)),
			float(surface.get("min_z", 0.0)))
		var max_v := Vector3(
			float(surface.get("max_x", 0.0)),
			float(surface.get("max_y", 0.0)),
			float(surface.get("max_z", 0.0)))
		var t_hit := _ray_aabb_t(ray_origin, ray_dir, min_v, max_v)
		if t_hit >= 0.0 and t_hit < best_t:
			best_t = t_hit
			best_item_id = item_id
	return best_item_id

func _clear_removal_highlight() -> void:
	if _highlighted_item_id != "":
		var prev_id := _highlighted_item_id
		if _item_mesh_nodes.has(prev_id) and _item_mesh_materials.has(prev_id):
			var node = _item_mesh_nodes[prev_id]
			if node != null and is_instance_valid(node):
				node.material_override = _item_mesh_materials[prev_id]
	_highlighted_item_id = ""

func _set_removal_highlight(item_id: String) -> void:
	if item_id == _highlighted_item_id:
		return
	_clear_removal_highlight()
	if item_id == "" or _removal_highlight_material == null:
		return
	var node = _item_mesh_nodes.get(item_id, null)
	if node == null or not is_instance_valid(node):
		return
	if node is MeshInstance3D:
		(node as MeshInstance3D).material_override = _removal_highlight_material
		_highlighted_item_id = item_id

func _update_removal_hover(mouse_pos: Vector2) -> void:
	if not _rmb_down or not _game_active or _game_waiting or _restart_confirm_open:
		_set_removal_highlight("")
		return
	if _is_mouse_over_ui(mouse_pos) or _game_pending_replacement_id != "":
		_set_removal_highlight("")
		return
	_set_removal_highlight(_pick_placed_item_at(mouse_pos))

func _on_scene_right_clicked(mouse_pos: Vector2) -> void:
	if not _game_active or _game_waiting or _restart_confirm_open:
		return
	if _is_mouse_over_ui(mouse_pos):
		return
	var item_id := _pick_placed_item_at(mouse_pos)
	if item_id == "":
		return
	if _game_pending_replacement_id != "":
		_game_message = "Сначала поставьте убранный товар: %s." % _game_pending_replacement_id
		_update_hud()
		return
	_remove_placed_item(item_id)

func _remove_placed_item(item_id: String) -> void:
	if _game_pending_replacement_id != "" or _restart_confirm_open:
		return
	var placement_index := -1
	for i in _game_placements.size():
		var pl: Dictionary = _game_placements[i]
		if str(pl.get("itemId", "")) == item_id:
			placement_index = i
			break
	if placement_index < 0:
		return
	if _highlighted_item_id == item_id:
		_clear_removal_highlight()
	_game_placements.remove_at(placement_index)
	if _item_mesh_nodes.has(item_id):
		var mesh_node = _item_mesh_nodes[item_id]
		if mesh_node != null and is_instance_valid(mesh_node):
			mesh_node.queue_free()
		_item_mesh_nodes.erase(item_id)
	_item_mesh_materials.erase(item_id)
	var filtered: Array = []
	for raw in _pick_surfaces:
		if typeof(raw) != TYPE_DICTIONARY:
			continue
		var surface: Dictionary = raw
		if bool(surface.get("is_box", false)) and str(surface.get("item_id", "")) == item_id:
			continue
		filtered.append(raw)
	_pick_surfaces = filtered
	_game_pending_replacement_id = item_id
	_game_message = "Товар %s убран — поставьте его снова." % item_id
	_hide_game_ghost()
	_prepare_current_game_item()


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


func _game_pallet_by_id(pallet_id: String) -> Dictionary:
	for raw_p in _game_pallets:
		if typeof(raw_p) != TYPE_DICTIONARY:
			continue
		var p: Dictionary = raw_p
		if str(p.get("id", "")) == pallet_id:
			return p
	return {}

func _game_placed_entries(pallet_id: String, exclude_item_id: String) -> Array:
	var placed: Array = []
	for raw_pl in _game_placements:
		if typeof(raw_pl) != TYPE_DICTIONARY:
			continue
		var pl: Dictionary = raw_pl
		if str(pl.get("palletId", "")) != pallet_id:
			continue
		if str(pl.get("itemId", "")) == exclude_item_id:
			continue
		var other_item := _game_item_by_id(str(pl.get("itemId", "")))
		if other_item.is_empty():
			continue
		placed.append({
			"item": other_item,
			"box": _game_box_for_placement(pl, other_item),
		})
	return placed

func _game_box_from_origin(oriented: Vector3i, x: int, y: int, z: int) -> Dictionary:
	return {
		"min_x": x,
		"min_y": y,
		"min_z": z,
		"max_x": x + oriented.x,
		"max_y": y + oriented.y,
		"max_z": z + oriented.z,
	}

func _game_evaluate_box_rules(
	item: Dictionary,
	pallet: Dictionary,
	candidate_box: Dictionary,
	placed: Array) -> Dictionary:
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

func _evaluate_game_candidate(candidate: Dictionary) -> Dictionary:
	var item_id := str(candidate.get("itemId", ""))
	var pallet_id := str(candidate.get("palletId", ""))
	var orientation := str(candidate.get("orientation", ""))
	var item := _game_item_by_id(item_id)
	if item.is_empty():
		return {"valid": false, "reason": "UnknownItem"}
	var pallet := _game_pallet_by_id(pallet_id)
	if pallet.is_empty():
		return {"valid": false, "reason": "UnknownPallet"}
	var allowed = item.get("allowedOrientations", null)
	if typeof(allowed) != TYPE_ARRAY or not allowed.has(orientation):
		return {"valid": false, "reason": "OrientationNotAllowed"}
	if _has_game_tag(item, "fragile") and orientation != "WDH" and orientation != "DWH":
		return {"valid": false, "reason": "OrientationNotUpright"}
	var candidate_box := _game_box_for_placement(candidate, item)
	var placed := _game_placed_entries(pallet_id, item_id)
	return _game_evaluate_box_rules(item, pallet, candidate_box, placed)


func _game_edge_origin_options(
	guides: Array,
	item_extent: int,
	min_origin: int,
	max_origin: int,
	raw_value: float,
	base_value: int) -> Array:
	var seen: Dictionary = {}
	var pairs: Array = []
	if base_value >= min_origin and base_value <= max_origin and base_value % 10 == 0:
		seen[base_value] = true
		pairs.append({"value": base_value, "delta": absf(float(base_value) - raw_value)})
	for guide_raw in guides:
		var guide := int(guide_raw)
		var guide_origins: Array = [guide, guide - item_extent]
		for origin_raw in guide_origins:
			var origin := int(origin_raw)
			if origin < min_origin or origin > max_origin:
				continue
			if origin % 10 != 0:
				continue
			if seen.has(origin):
				continue
			seen[origin] = true
			pairs.append({"value": origin, "delta": absf(float(origin) - raw_value)})
	for i in range(1, pairs.size()):
		var current = pairs[i]
		var j := i - 1
		while j >= 0 and float(pairs[j]["delta"]) > float(current["delta"]):
			pairs[j + 1] = pairs[j]
			j -= 1
		pairs[j + 1] = current
	var result: Array = []
	for pair in pairs:
		result.append(int(pair["value"]))
	return result

func _game_find_nearest_valid(
	item: Dictionary,
	pallet: Dictionary,
	orientation: String,
	oriented: Vector3i,
	base_x: int,
	base_y: int,
	z: int,
	raw_x: float,
	raw_y: float,
	guides_x: Array,
	guides_y: Array,
	low_x: int,
	high_x: int,
	low_y: int,
	high_y: int) -> Dictionary:
	var pallet_id := str(pallet.get("id", ""))
	var item_id := str(item.get("id", ""))
	var base_check := _evaluate_game_candidate({
		"itemId": item_id,
		"palletId": pallet_id,
		"orientation": orientation,
		"origin": {"x": base_x, "y": base_y, "z": z},
	})
	if base_check.get("valid", false) == true:
		return {"found": true, "x": base_x, "y": base_y}
	var reason := str(base_check.get("reason", ""))
	if reason == "UnknownItem" or reason == "UnknownPallet" or reason == "OrientationNotAllowed" or reason == "OrientationNotUpright" or reason == "BelowPalletBase" or reason == "HeightExceeded":
		return {"found": false, "x": base_x, "y": base_y}
	var overhang_tolerance := int(_game_settings.get("overhangToleranceMm", 0))
	if oriented.x > int(pallet.get("width", 0)) + overhang_tolerance or oriented.y > int(pallet.get("depth", 0)) + overhang_tolerance:
		return {"found": false, "x": base_x, "y": base_y}
	if z + oriented.z - int(pallet.get("maxHeight", 0)) > int(_game_settings.get("heightToleranceMm", 0)):
		return {"found": false, "x": base_x, "y": base_y}

	var placed := _game_placed_entries(pallet_id, item_id)
	var xs := _game_edge_origin_options(guides_x, oriented.x, low_x, high_x, raw_x, base_x)
	var ys := _game_edge_origin_options(guides_y, oriented.y, low_y, high_y, raw_y, base_y)
	var found := false
	var best_dist := INF
	var best_x := base_x
	var best_y := base_y
	for cx_raw in xs:
		var cx := int(cx_raw)
		var dx := float(cx) - raw_x
		var dx2 := dx * dx
		if found and dx2 > best_dist:
			break
		for cy_raw in ys:
			var cy := int(cy_raw)
			var dy := float(cy) - raw_y
			var dist := dx2 + dy * dy
			if found and dist >= best_dist:
				break
			var box := _game_box_from_origin(oriented, cx, cy, z)
			if _game_evaluate_box_rules(item, pallet, box, placed).get("valid", false) != true:
				continue
			found = true
			best_dist = dist
			best_x = cx
			best_y = cy

	var max_ring := 10
	if found:
		max_ring = mini(max_ring, int(floor(sqrt(best_dist) / 10.0)))
	for step in range(1, max_ring + 1):
		for dix in range(-step, step + 1):
			for diy in range(-step, step + 1):
				if maxi(absi(dix), absi(diy)) != step:
					continue
				var cx := base_x + dix * 10
				var cy := base_y + diy * 10
				if cx < low_x or cx > high_x or cy < low_y or cy > high_y:
					continue
				var dx := float(cx) - raw_x
				var dy := float(cy) - raw_y
				var dist := dx * dx + dy * dy
				if found and dist >= best_dist:
					continue
				var box := _game_box_from_origin(oriented, cx, cy, z)
				if _game_evaluate_box_rules(item, pallet, box, placed).get("valid", false) != true:
					continue
				found = true
				best_dist = dist
				best_x = cx
				best_y = cy

	if found:
		return {"found": true, "x": best_x, "y": best_y}
	return {"found": false, "x": base_x, "y": base_y}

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


func _add_box(parent: Node3D, placement: Dictionary, pallet_w: float, pallet_d: float, color: Color, diff_highlighted: bool = false) -> void:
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
	if diff_highlighted and _diff_highlight_material != null:
		mesh_instance.material_override = _diff_highlight_material
		_diff_render_ids[item_id] = true

	# Engine: X right, Y depth, Z up. Godot: X right, Y up, Z depth.
	# Center pallet in X/Z and place base at Y=0.
	var cx := (ox + sx / 2.0 - pallet_w / 2.0) * MM
	var cy := (oz + sz / 2.0) * MM
	var cz := (oy + sy / 2.0 - pallet_d / 2.0) * MM
	mesh_instance.position = Vector3(cx, cy, cz)
	mesh_instance.name = "Item_" + _sanitize_name(item_id)
	parent.add_child(mesh_instance)
	_item_mesh_nodes[item_id] = mesh_instance
	_item_mesh_materials[item_id] = mat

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

func _ready() -> void:
	_autotest = OS.get_environment("COMPACTY_AUTOTEST") == "1"
	add_child(_client)
	_client.solve_succeeded.connect(_on_solve_succeeded)
	_client.solve_failed.connect(_on_solve_failed)
	_load_game_records()
	_build_scene()
	_build_ui()
	_load_initial_game()

func _load_initial_game() -> void:
	var text := FileAccess.get_file_as_string(DEFAULT_REQUEST_PATH)
	if text.strip_edges() == "":
		_on_startup_error("Не найден набор данных: %s" % DEFAULT_REQUEST_PATH)
		return
	if not _start_game_from_text(text, DEMO_RECORD_KEY):
		_on_startup_error("Не удалось прочитать набор данных демо.")

func _on_startup_error(text: String) -> void:
	if _autotest:
		_autotest_fail(text)
		return
	_game_message = text
	_update_hud()

func _autotest_pass() -> void:
	print("COMPACTY_AUTOTEST: MANUAL_OK")
	print("COMPACTY_AUTOTEST: OK")
	get_tree().quit(0)

func _autotest_fail(message: String) -> void:
	print("COMPACTY_AUTOTEST: FAIL")
	print(message)
	print("COMPACTY_AUTOTEST: ERROR")
	get_tree().quit(1)

func _build_ui() -> void:
	var canvas := CanvasLayer.new()
	add_child(canvas)

	_hud_panel = PanelContainer.new()
	_hud_panel.position = Vector2(16, 16)
	canvas.add_child(_hud_panel)
	var hud_margin := MarginContainer.new()
	hud_margin.add_theme_constant_override("margin_left", 14)
	hud_margin.add_theme_constant_override("margin_right", 14)
	hud_margin.add_theme_constant_override("margin_top", 12)
	hud_margin.add_theme_constant_override("margin_bottom", 12)
	_hud_panel.add_child(hud_margin)
	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 8)
	hud_margin.add_child(vbox)

	_item_label = Label.new()
	_item_label.add_theme_font_size_override("font_size", 18)
	_item_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vbox.add_child(_item_label)

	var stats := HFlowContainer.new()
	stats.add_theme_constant_override("h_separation", 14)
	stats.add_theme_constant_override("v_separation", 4)
	vbox.add_child(stats)

	_time_label = Label.new()
	stats.add_child(_time_label)
	_placed_label = Label.new()
	stats.add_child(_placed_label)
	_record_label = Label.new()
	stats.add_child(_record_label)

	_message_label = Label.new()
	_message_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_message_label.visible = false
	vbox.add_child(_message_label)

	_build_legend(canvas)
	_build_finish_card(canvas)
	_build_restart_confirm(canvas)

	get_viewport().size_changed.connect(_layout_ui)
	_layout_ui()

func _build_legend(canvas: CanvasLayer) -> void:
	_legend_panel = PanelContainer.new()
	canvas.add_child(_legend_panel)
	var legend_margin := MarginContainer.new()
	legend_margin.add_theme_constant_override("margin_left", 12)
	legend_margin.add_theme_constant_override("margin_right", 12)
	legend_margin.add_theme_constant_override("margin_top", 10)
	legend_margin.add_theme_constant_override("margin_bottom", 10)
	_legend_panel.add_child(legend_margin)
	var legend_vbox := VBoxContainer.new()
	legend_vbox.add_theme_constant_override("separation", 5)
	legend_margin.add_child(legend_vbox)
	var legend_title := Label.new()
	legend_title.text = "Управление"
	legend_title.add_theme_font_size_override("font_size", 16)
	legend_vbox.add_child(legend_title)
	_add_legend_line(legend_vbox, "ЛКМ по сцене — поставить товар")
	_add_legend_line(legend_vbox, "ПКМ по коробке — убрать её (нужно поставить снова)")
	_add_legend_line(legend_vbox, "Удерживайте ПКМ — подсветка удаляемой коробки")
	_add_legend_line(legend_vbox, "Shift+Q / Shift+E — поворот вокруг вертикальной оси")
	_add_legend_line(legend_vbox, "Q / E — наклон вокруг горизонтальной оси")
	_add_legend_line(legend_vbox, "Перетаскивание ЛКМ — вращать камеру")
	_add_legend_line(legend_vbox, "Колесо мыши — масштаб")
	_add_legend_line(legend_vbox, "R — начать заново (с подтверждением)")
	_add_legend_swatch_line(legend_vbox, Color(0.25, 0.90, 0.50), "зелёный призрак — можно ставить")
	_add_legend_swatch_line(legend_vbox, Color(0.95, 0.28, 0.24), "красный призрак — сюда нельзя")

func _add_legend_line(parent: VBoxContainer, text: String) -> void:
	var label := Label.new()
	label.text = text
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.add_theme_font_size_override("font_size", 14)
	parent.add_child(label)

func _add_legend_swatch_line(parent: VBoxContainer, color: Color, text: String) -> void:
	var row := HBoxContainer.new()
	row.add_theme_constant_override("separation", 8)
	var swatch := ColorRect.new()
	swatch.color = color
	swatch.custom_minimum_size = Vector2(14, 14)
	swatch.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	row.add_child(swatch)
	var label := Label.new()
	label.text = text
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.add_theme_font_size_override("font_size", 14)
	label.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(label)
	parent.add_child(row)

func _build_finish_card(canvas: CanvasLayer) -> void:
	_finish_panel = PanelContainer.new()
	_finish_panel.visible = false
	canvas.add_child(_finish_panel)
	var finish_margin := MarginContainer.new()
	finish_margin.add_theme_constant_override("margin_left", 20)
	finish_margin.add_theme_constant_override("margin_right", 20)
	finish_margin.add_theme_constant_override("margin_top", 18)
	finish_margin.add_theme_constant_override("margin_bottom", 18)
	_finish_panel.add_child(finish_margin)
	var finish_vbox := VBoxContainer.new()
	finish_vbox.add_theme_constant_override("separation", 8)
	finish_margin.add_child(finish_vbox)

	_finish_compact_label = Label.new()
	_finish_compact_label.add_theme_font_size_override("font_size", 18)
	_finish_compact_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_compact_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_finish_compact_label.visible = false
	finish_vbox.add_child(_finish_compact_label)
	_finish_title_label = Label.new()
	_finish_title_label.add_theme_font_size_override("font_size", 22)
	_finish_title_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_title_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	finish_vbox.add_child(_finish_title_label)
	_finish_score_label = Label.new()
	_finish_score_label.add_theme_font_size_override("font_size", 28)
	_finish_score_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_score_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	finish_vbox.add_child(_finish_score_label)
	_finish_result_label = Label.new()
	_finish_result_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_result_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	finish_vbox.add_child(_finish_result_label)
	_finish_details_label = Label.new()
	_finish_details_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_details_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	finish_vbox.add_child(_finish_details_label)
	_finish_record_label = Label.new()
	_finish_record_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_record_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	finish_vbox.add_child(_finish_record_label)
	_finish_auto_label = Label.new()
	_finish_auto_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_auto_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	finish_vbox.add_child(_finish_auto_label)
	_finish_diff_label = Label.new()
	_finish_diff_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_finish_diff_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	_finish_diff_label.add_theme_font_size_override("font_size", 14)
	_finish_diff_label.visible = false
	finish_vbox.add_child(_finish_diff_label)

	var finish_buttons := HFlowContainer.new()
	finish_buttons.alignment = FlowContainer.ALIGNMENT_CENTER
	finish_buttons.add_theme_constant_override("h_separation", 8)
	finish_vbox.add_child(finish_buttons)
	_diff_toggle_button = CheckButton.new()
	_diff_toggle_button.text = "Подсветить отличия"
	_diff_toggle_button.tooltip_text = "Подсвечивать розовым товары, размещённые иначе, чем в другой раскладке"
	_diff_toggle_button.button_pressed = true
	_diff_toggle_button.visible = false
	_diff_toggle_button.toggled.connect(_on_diff_toggle_toggled)
	finish_buttons.add_child(_diff_toggle_button)
	_layout_toggle_button = Button.new()
	_layout_toggle_button.text = "Показать авторасчёт"
	_layout_toggle_button.tooltip_text = "Переключить 3D-сцену между ручной и автоматической раскладкой"
	_layout_toggle_button.visible = false
	_layout_toggle_button.pressed.connect(_on_layout_toggle_pressed)
	finish_buttons.add_child(_layout_toggle_button)
	_finish_collapse_button = Button.new()
	_finish_collapse_button.text = "Свернуть"
	_finish_collapse_button.tooltip_text = "Свернуть карточку, чтобы увидеть раскладку"
	_finish_collapse_button.pressed.connect(_on_finish_collapse_pressed)
	finish_buttons.add_child(_finish_collapse_button)
	_play_again_button = Button.new()
	_play_again_button.text = "▶ Играть снова"
	_play_again_button.pressed.connect(_on_play_again_pressed)
	finish_buttons.add_child(_play_again_button)

func _build_restart_confirm(canvas: CanvasLayer) -> void:
	_restart_confirm_panel = PanelContainer.new()
	_restart_confirm_panel.visible = false
	canvas.add_child(_restart_confirm_panel)
	var margin := MarginContainer.new()
	margin.add_theme_constant_override("margin_left", 20)
	margin.add_theme_constant_override("margin_right", 20)
	margin.add_theme_constant_override("margin_top", 18)
	margin.add_theme_constant_override("margin_bottom", 18)
	_restart_confirm_panel.add_child(margin)
	var vbox := VBoxContainer.new()
	vbox.add_theme_constant_override("separation", 10)
	margin.add_child(vbox)
	_restart_confirm_title_label = Label.new()
	_restart_confirm_title_label.text = "Начать заново?"
	_restart_confirm_title_label.add_theme_font_size_override("font_size", 22)
	_restart_confirm_title_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_restart_confirm_title_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vbox.add_child(_restart_confirm_title_label)
	_restart_confirm_text_label = Label.new()
	_restart_confirm_text_label.text = "Текущий прогресс будет потерян."
	_restart_confirm_text_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_restart_confirm_text_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	vbox.add_child(_restart_confirm_text_label)
	var buttons := HFlowContainer.new()
	buttons.alignment = FlowContainer.ALIGNMENT_CENTER
	buttons.add_theme_constant_override("h_separation", 8)
	vbox.add_child(buttons)
	_restart_confirm_no_button = Button.new()
	_restart_confirm_no_button.text = "Отмена"
	_restart_confirm_no_button.pressed.connect(_cancel_restart_confirmation)
	buttons.add_child(_restart_confirm_no_button)
	_restart_confirm_yes_button = Button.new()
	_restart_confirm_yes_button.text = "Начать заново"
	_restart_confirm_yes_button.pressed.connect(_confirm_restart)
	buttons.add_child(_restart_confirm_yes_button)

func _layout_ui() -> void:
	if _hud_panel == null:
		return
	var margin := 16.0
	var viewport_size: Vector2 = get_viewport().get_visible_rect().size
	var available_width: float = maxf(240.0, viewport_size.x - margin * 2.0)
	var preferred_width: float = clampf(viewport_size.x * 0.42, 360.0, 620.0)
	var panel_width: float = minf(available_width, preferred_width)
	_hud_panel.position = Vector2(margin, margin)
	_hud_panel.size = Vector2(panel_width, 0)
	var content_width: float = maxf(1.0, panel_width - 36.0)
	_item_label.custom_minimum_size = Vector2(content_width, 0.0)
	_message_label.custom_minimum_size = Vector2(content_width, 0.0)
	if _legend_panel != null:
		var legend_width: float = minf(available_width, clampf(viewport_size.x * 0.27, 230.0, 340.0))
		_legend_panel.custom_minimum_size = Vector2(legend_width, 0.0)
		_legend_panel.size = Vector2(legend_width, 0.0)
		var legend_min: Vector2 = _legend_panel.get_combined_minimum_size()
		_legend_panel.size = Vector2(legend_width, legend_min.y)
		_legend_panel.position = Vector2(
			maxf(margin, viewport_size.x - legend_width - margin),
			maxf(margin, viewport_size.y - legend_min.y - margin))
	if _finish_panel != null:
		var finish_width: float = minf(available_width, 540.0)
		_finish_panel.custom_minimum_size = Vector2(finish_width, 0)
		var finish_content_width: float = maxf(1.0, finish_width - 48.0)
		_finish_compact_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_title_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_score_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_result_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_details_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_record_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_auto_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_diff_label.custom_minimum_size = Vector2(finish_content_width, 0.0)
		_finish_panel.reset_size()
		var finish_size: Vector2 = _finish_panel.get_combined_minimum_size()
		_finish_panel.size = finish_size
		var finish_y: float = margin if _finish_collapsed else maxf(margin, (viewport_size.y - finish_size.y) / 2.0)
		_finish_panel.position = Vector2(
			maxf(margin, (viewport_size.x - finish_size.x) / 2.0),
			finish_y)
	if _restart_confirm_panel != null:
		var confirm_width: float = minf(available_width, 420.0)
		_restart_confirm_panel.custom_minimum_size = Vector2(confirm_width, 0)
		var confirm_content_width: float = maxf(1.0, confirm_width - 40.0)
		_restart_confirm_title_label.custom_minimum_size = Vector2(confirm_content_width, 0.0)
		_restart_confirm_text_label.custom_minimum_size = Vector2(confirm_content_width, 0.0)
		var confirm_size: Vector2 = _restart_confirm_panel.get_combined_minimum_size()
		_restart_confirm_panel.size = confirm_size
		_restart_confirm_panel.position = Vector2(
			maxf(margin, (viewport_size.x - confirm_size.x) / 2.0),
			maxf(margin, (viewport_size.y - confirm_size.y) / 2.0))

func _set_hud_visible(is_visible: bool) -> void:
	if _hud_panel != null:
		_hud_panel.visible = is_visible
	if _legend_panel != null:
		_legend_panel.visible = is_visible

func _apply_finish_card_mode() -> void:
	if _finish_panel == null:
		return
	var expanded := not _finish_collapsed
	_finish_title_label.visible = expanded
	_finish_score_label.visible = expanded and _finish_score_label.text != ""
	_finish_result_label.visible = expanded and _finish_result_label.text != ""
	_finish_details_label.visible = expanded and _finish_details_label.text != ""
	_finish_record_label.visible = expanded and _finish_record_label.text != ""
	_finish_auto_label.visible = expanded and _finish_auto_label.text != ""
	_finish_diff_label.visible = expanded and _finish_diff_label.text != ""
	_finish_compact_label.visible = _finish_collapsed
	if _finish_collapse_button != null:
		_finish_collapse_button.text = "Развернуть" if _finish_collapsed else "Свернуть"
		_finish_collapse_button.tooltip_text = "Показать подробности финиша" if _finish_collapsed else "Свернуть карточку, чтобы увидеть раскладку"

func _set_finish_collapsed(collapsed: bool) -> void:
	_finish_collapsed = collapsed
	_apply_finish_card_mode()
	if _finish_panel != null and _finish_panel.visible:
		_layout_ui()

func _on_finish_collapse_pressed() -> void:
	if _finish_panel == null or not _finish_panel.visible:
		return
	_finish_collapsed_auto = false
	_set_finish_collapsed(not _finish_collapsed)

func _show_finish_card(
	title_text: String,
	score_text: String,
	result_text: String,
	details_text: String,
	record_text: String,
	auto_text: String,
	buttons_enabled: bool) -> void:
	_finish_panel.visible = true
	_finish_title_label.text = title_text
	_finish_score_label.text = score_text
	_finish_result_label.text = result_text
	_finish_details_label.text = details_text
	_finish_record_label.text = record_text
	_finish_auto_label.text = auto_text
	_finish_compact_label.text = title_text if score_text == "" else "%s · %s" % [title_text, score_text]
	_apply_finish_card_mode()
	_set_finish_buttons_enabled(buttons_enabled)
	_layout_ui()

func _has_auto_layout() -> bool:
	if _game_auto_layout_response.is_empty():
		return false
	if _game_auto_layout_response.get("ok", false) != true:
		return false
	return typeof(_game_auto_layout_response.get("finalLayout", null)) == TYPE_DICTIONARY

func _refresh_layout_toggle() -> void:
	if _layout_toggle_button == null:
		return
	var available := _has_auto_layout()
	_layout_toggle_button.visible = available
	if not available:
		_showing_auto_layout = false
		_layout_toggle_button.text = "Показать авторасчёт"
	else:
		_layout_toggle_button.text = "Показать мою раскладку" if _showing_auto_layout else "Показать авторасчёт"
	_layout_toggle_button.disabled = not available or _game_waiting

func _has_layout_diff() -> bool:
	return not _game_manual_layout_response.is_empty() and _has_auto_layout()

func _plural_items(count: int) -> String:
	var last_two := count % 100
	if last_two >= 11 and last_two <= 14:
		return "товаров"
	var last := count % 10
	if last == 1:
		return "товар"
	if last >= 2 and last <= 4:
		return "товара"
	return "товаров"

func _refresh_diff_controls() -> void:
	var has_diff := _has_layout_diff()
	if _diff_toggle_button != null:
		_diff_toggle_button.visible = has_diff
		_diff_toggle_button.disabled = not has_diff or _game_waiting
		_diff_toggle_button.set_pressed_no_signal(_diff_highlight_enabled)
	if _finish_diff_label != null:
		var current_diff_ids := _current_layout_diff_ids()
		if not has_diff:
			_finish_diff_label.text = ""
		elif current_diff_ids.is_empty():
			_finish_diff_label.text = "Отличия: раскладки совпадают (сдвиг до %d мм не считается отличием)." % DIFF_POSITION_TOLERANCE_MM
		else:
			_finish_diff_label.text = "Отличия: подсвечено %d %s розовым — сдвиг больше %d мм, другая ориентация или товар только в одной раскладке." % [
				current_diff_ids.size(),
				_plural_items(current_diff_ids.size()),
				DIFF_POSITION_TOLERANCE_MM,
			]
	_apply_finish_card_mode()

func _clear_layout_diff_ids() -> void:
	_layout_diff_manual_ids = {}
	_layout_diff_auto_ids = {}

func _current_layout_diff_ids() -> Dictionary:
	if _showing_auto_layout:
		return _layout_diff_auto_ids
	return _layout_diff_manual_ids

func _set_finish_buttons_enabled(enabled: bool) -> void:
	if _play_again_button != null:
		_play_again_button.disabled = not enabled
	_refresh_layout_toggle()
	if _layout_toggle_button != null and not enabled:
		_layout_toggle_button.disabled = true
	_refresh_diff_controls()
	if _diff_toggle_button != null and not enabled:
		_diff_toggle_button.disabled = true

func _placements_by_item_id(response: Dictionary) -> Dictionary:
	var result: Dictionary = {}
	var layout = response.get("finalLayout", null)
	if typeof(layout) != TYPE_DICTIONARY:
		return result
	var pallets = layout.get("pallets", [])
	if typeof(pallets) != TYPE_ARRAY:
		return result
	for p in pallets:
		if typeof(p) != TYPE_DICTIONARY:
			continue
		var pallet_raw = p.get("pallet", null)
		var pallet_id := ""
		if typeof(pallet_raw) == TYPE_DICTIONARY:
			pallet_id = str((pallet_raw as Dictionary).get("id", ""))
		var placements = p.get("placements", [])
		if typeof(placements) != TYPE_ARRAY:
			continue
		for raw in placements:
			if typeof(raw) != TYPE_DICTIONARY:
				continue
			var pl: Dictionary = raw
			var item_id := str(pl.get("itemId", ""))
			if item_id == "":
				continue
			var origin_raw = pl.get("origin", {})
			var size_raw = pl.get("size", {})
			var origin: Dictionary = origin_raw if typeof(origin_raw) == TYPE_DICTIONARY else {}
			var size: Dictionary = size_raw if typeof(size_raw) == TYPE_DICTIONARY else {}
			result[item_id] = {
				"item_id": item_id,
				"type_id": str(pl.get("typeId", "")),
				"pallet_id": pallet_id,
				"x": int(round(float(origin.get("x", 0)))),
				"y": int(round(float(origin.get("y", 0)))),
				"z": int(round(float(origin.get("z", 0)))),
				"width": int(round(float(size.get("width", 0)))),
				"depth": int(round(float(size.get("depth", 0)))),
				"height": int(round(float(size.get("height", 0)))),
			}
	return result

func _placement_match_distance(first: Dictionary, second: Dictionary, tolerance_mm: int) -> int:
	if str(first.get("pallet_id", "")) != str(second.get("pallet_id", "")):
		return -1
	var first_type := str(first.get("type_id", ""))
	var second_type := str(second.get("type_id", ""))
	if first_type != "" and second_type != "" and first_type != second_type:
		return -1
	if int(first.get("width", 0)) != int(second.get("width", 0)):
		return -1
	if int(first.get("depth", 0)) != int(second.get("depth", 0)):
		return -1
	if int(first.get("height", 0)) != int(second.get("height", 0)):
		return -1
	var dx := absi(int(first.get("x", 0)) - int(second.get("x", 0)))
	var dy := absi(int(first.get("y", 0)) - int(second.get("y", 0)))
	var dz := absi(int(first.get("z", 0)) - int(second.get("z", 0)))
	if dx > tolerance_mm or dy > tolerance_mm or dz > tolerance_mm:
		return -1
	return dx * dx + dy * dy + dz * dz

func _placements_match(first: Dictionary, second: Dictionary, tolerance_mm: int = DIFF_POSITION_TOLERANCE_MM) -> bool:
	return _placement_match_distance(first, second, tolerance_mm) >= 0

func _diff_candidate_less(a: Dictionary, b: Dictionary) -> bool:
	var da := int(a.get("dist", 0))
	var db := int(b.get("dist", 0))
	if da != db:
		return da < db
	return str(a.get("id", "")) < str(b.get("id", ""))

func _try_layout_match(left_id: String, adjacency: Dictionary, match_right: Dictionary, visited: Dictionary) -> bool:
	var neighbors_raw = adjacency.get(left_id, [])
	if typeof(neighbors_raw) != TYPE_ARRAY:
		return false
	var neighbors: Array = neighbors_raw
	for raw_right in neighbors:
		var right_id := str(raw_right)
		if visited.has(right_id):
			continue
		visited[right_id] = true
		if not match_right.has(right_id):
			match_right[right_id] = left_id
			return true
		var previous_left := str(match_right[right_id])
		if _try_layout_match(previous_left, adjacency, match_right, visited):
			match_right[right_id] = left_id
			return true
	return false

func _diff_unmatched_ids(first: Dictionary, second: Dictionary, tolerance_mm: int = DIFF_POSITION_TOLERANCE_MM) -> Dictionary:
	var first_map := _placements_by_item_id(first)
	var second_map := _placements_by_item_id(second)
	var first_ids: Array = []
	for raw_id in first_map.keys():
		first_ids.append(str(raw_id))
	first_ids.sort()
	var second_ids: Array = []
	for raw_id in second_map.keys():
		second_ids.append(str(raw_id))
	second_ids.sort()
	var adjacency: Dictionary = {}
	for raw_left in first_ids:
		var left_id := str(raw_left)
		var left_pl: Dictionary = first_map[left_id]
		var candidates: Array = []
		for raw_right in second_ids:
			var right_id := str(raw_right)
			var dist := _placement_match_distance(left_pl, second_map[right_id], tolerance_mm)
			if dist < 0:
				continue
			candidates.append({"id": right_id, "dist": dist})
		candidates.sort_custom(_diff_candidate_less)
		var ordered: Array = []
		for raw_candidate in candidates:
			var candidate: Dictionary = raw_candidate
			ordered.append(str(candidate.get("id", "")))
		adjacency[left_id] = ordered
	var match_right: Dictionary = {}
	for raw_left in first_ids:
		var visited: Dictionary = {}
		_try_layout_match(str(raw_left), adjacency, match_right, visited)
	var matched_left: Dictionary = {}
	for raw_right in match_right.keys():
		matched_left[str(match_right[raw_right])] = true
	var first_unmatched: Dictionary = {}
	for raw_left in first_ids:
		var left_id := str(raw_left)
		if not matched_left.has(left_id):
			first_unmatched[left_id] = true
	var second_unmatched: Dictionary = {}
	for raw_right in second_ids:
		var right_id := str(raw_right)
		if not match_right.has(right_id):
			second_unmatched[right_id] = true
	return {"first": first_unmatched, "second": second_unmatched}

func _diff_item_ids_between(first: Dictionary, second: Dictionary, tolerance_mm: int = DIFF_POSITION_TOLERANCE_MM) -> Dictionary:
	var unmatched := _diff_unmatched_ids(first, second, tolerance_mm)
	var diff: Dictionary = {}
	var first_unmatched = unmatched.get("first", {})
	if typeof(first_unmatched) == TYPE_DICTIONARY:
		for raw_id in first_unmatched.keys():
			diff[str(raw_id)] = true
	var second_unmatched = unmatched.get("second", {})
	if typeof(second_unmatched) == TYPE_DICTIONARY:
		for raw_id in second_unmatched.keys():
			diff[str(raw_id)] = true
	return diff

func _recompute_layout_diff() -> void:
	if _has_layout_diff():
		var unmatched := _diff_unmatched_ids(_game_manual_layout_response, _game_auto_layout_response)
		var manual_unmatched = unmatched.get("first", {})
		var auto_unmatched = unmatched.get("second", {})
		_layout_diff_manual_ids = manual_unmatched if typeof(manual_unmatched) == TYPE_DICTIONARY else {}
		_layout_diff_auto_ids = auto_unmatched if typeof(auto_unmatched) == TYPE_DICTIONARY else {}
	else:
		_clear_layout_diff_ids()

func _render_finish_layout() -> void:
	var response: Dictionary = _game_auto_layout_response if _showing_auto_layout else _game_manual_layout_response
	if response.is_empty():
		return
	var diff_ids: Dictionary = {}
	if _diff_highlight_enabled and _has_layout_diff():
		diff_ids = _current_layout_diff_ids()
	_render_response(response, diff_ids)

func _on_diff_toggle_toggled(pressed: bool) -> void:
	if not _has_layout_diff():
		return
	_diff_highlight_enabled = pressed
	_render_finish_layout()
	_refresh_diff_controls()
	_layout_ui()

func _on_layout_toggle_pressed() -> void:
	if _finish_panel == null or not _finish_panel.visible:
		return
	if _client.is_running() or _game_waiting:
		return
	if _game_manual_layout_response.is_empty() or not _has_auto_layout():
		return
	_showing_auto_layout = not _showing_auto_layout
	if _showing_auto_layout:
		_render_finish_layout()
		if not _finish_collapsed:
			_finish_collapsed_auto = true
			_set_finish_collapsed(true)
	else:
		_render_finish_layout()
		if _finish_collapsed and _finish_collapsed_auto:
			_finish_collapsed_auto = false
			_set_finish_collapsed(false)
	_refresh_layout_toggle()
	_refresh_diff_controls()
	_layout_ui()

func _show_message(text: String) -> void:
	if _finish_panel != null and _finish_panel.visible:
		_finish_auto_label.text = text
		_apply_finish_card_mode()
		_layout_ui()
		return
	_game_message = text
	_update_hud()

func _start_game_from_text(request_text: String, record_key: String) -> bool:
	if _client.is_running():
		return false
	if not _parse_game_request(request_text):
		return false
	_game_request_text = request_text
	_game_record_key = record_key
	_game_active = true
	_game_finished = false
	_game_waiting = false
	_game_timer_started = false
	_game_elapsed_sec = 0.0
	_game_final_elapsed_ms = 0
	_game_last_timer_tenth = -1
	_game_placements = []
	_game_current_index = 0
	_game_pending_replacement_id = ""
	_game_message = ""
	_game_pending_candidate = {}
	_game_manual_layout_response = {}
	_game_auto_layout_response = {}
	_showing_auto_layout = false
	_clear_layout_diff_ids()
	_diff_render_ids = {}
	_diff_highlight_enabled = true
	_finish_collapsed = false
	_finish_collapsed_auto = false
	_game_finish_score = 0
	_pending_action = ""
	_click_candidate = false
	_dragging = false
	_rmb_down = false
	_restart_confirm_open = false
	if _restart_confirm_panel != null:
		_restart_confirm_panel.visible = false
	_clear_removal_highlight()
	_hide_game_ghost()
	_clear_layout()
	_finish_panel.visible = false
	_refresh_layout_toggle()
	_refresh_diff_controls()
	_set_hud_visible(true)
	_populate_game_pallets()
	_prepare_current_game_item()
	_layout_ui()
	_send_game_evaluation(_game_layout_json([]), "game_start")
	if not _game_waiting:
		_game_timer_started = true
	return true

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

	var pallets: Array = []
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
		pallets.append({
			"id": pallet_id,
			"width": width,
			"depth": depth,
			"maxHeight": max_height,
		})
	if pallets.is_empty():
		return false

	var types: Dictionary = {}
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
		types[type_id] = {
			"width": width,
			"depth": depth,
			"height": height,
			"allowedOrientations": allowed,
			"tags": type_tags,
		}

	var items: Array = []
	var items_by_id: Dictionary = {}
	var total_volume := 0
	for it in items_raw:
		if typeof(it) != TYPE_DICTIONARY:
			continue
		var item_dict: Dictionary = it
		var item_id := str(item_dict.get("id", ""))
		var type_id := str(item_dict.get("typeId", ""))
		if item_id == "" or not types.has(type_id):
			return false
		var type_data: Dictionary = types[type_id]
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
		items.append(item_data)
		items_by_id[item_id] = item_data
		total_volume += volume
	if items.is_empty():
		return false

	var settings := {
		"minSupportRatio": 1.0,
		"supportTolerance": 0.0,
		"overhangToleranceMm": 0,
		"heightToleranceMm": 0,
	}
	var settings_raw = root.get("settings", null)
	if typeof(settings_raw) == TYPE_DICTIONARY:
		var settings_dict: Dictionary = settings_raw
		var support_raw = settings_dict.get("support", null)
		if typeof(support_raw) == TYPE_DICTIONARY:
			var support: Dictionary = support_raw
			settings["minSupportRatio"] = _parse_game_ratio(support.get("minSupportRatio", null), 1.0)
			settings["supportTolerance"] = _parse_game_ratio(support.get("supportTolerance", null), 0.0)
		var boundaries_raw = settings_dict.get("boundaries", null)
		if typeof(boundaries_raw) == TYPE_DICTIONARY:
			var boundaries: Dictionary = boundaries_raw
			settings["overhangToleranceMm"] = int(boundaries.get("overhangToleranceMm", 0))
			settings["heightToleranceMm"] = int(boundaries.get("heightToleranceMm", 0))

	_game_pallets = pallets
	_game_types = types
	_game_items = items
	_game_items_by_id = items_by_id
	_game_total_volume = total_volume
	_game_settings = settings
	return true

func _populate_orientations(item: Dictionary) -> void:
	_game_orientations = []
	var allowed_names: Array = []
	var allowed_raw = item.get("allowedOrientations", [])
	if typeof(allowed_raw) == TYPE_ARRAY:
		allowed_names = allowed_raw
	var size := {
		"width": int(item.get("width", 0)),
		"depth": int(item.get("depth", 0)),
		"height": int(item.get("height", 0)),
	}
	var seen_names := {}
	for orientation_name in ORIENTATION_ORDER:
		var orientation_text := str(orientation_name)
		if not allowed_names.has(orientation_text):
			continue
		if seen_names.has(orientation_text):
			continue
		seen_names[orientation_text] = true
		var oriented := _apply_orientation(orientation_text, size)
		_game_orientations.append({
			"name": orientation_text,
			"size": oriented,
		})
	if _game_orientations.is_empty():
		_game_orientations.append({
			"name": "WDH",
			"size": Vector3i(int(item.get("width", 0)), int(item.get("depth", 0)), int(item.get("height", 0))),
		})
	_game_orientation_index = 0
	_ghost_orientation_quat = Quaternion.IDENTITY

func _current_orientation_name() -> String:
	if _game_orientation_index >= 0 and _game_orientation_index < _game_orientations.size():
		var entry: Dictionary = _game_orientations[_game_orientation_index]
		return str(entry.get("name", "WDH"))
	return "WDH"

func _orientation_axis_target(axis: String) -> String:
	var name := _current_orientation_name()
	if axis == "yaw":
		match name:
			"WDH":
				return "DWH"
			"DWH":
				return "WDH"
			"WHD":
				return "HWD"
			"HWD":
				return "WHD"
			"DHW":
				return "HDW"
			"HDW":
				return "DHW"
	elif axis == "roll":
		match name:
			"WDH":
				return "HDW"
			"HDW":
				return "WDH"
			"DWH":
				return "HWD"
			"HWD":
				return "DWH"
			"WHD":
				return "DHW"
			"DHW":
				return "WHD"
	else:
		match name:
			"WDH":
				return "WHD"
			"WHD":
				return "WDH"
			"DWH":
				return "DHW"
			"DHW":
				return "DWH"
			"HWD":
				return "HDW"
			"HDW":
				return "HWD"
	return ""

func _orientation_index_for(orientation_name: String) -> int:
	for i in _game_orientations.size():
		var entry: Dictionary = _game_orientations[i]
		if str(entry.get("name", "")) == orientation_name:
			return i
	return -1

func _orientation_axis_delta(axis: String, direction: int) -> Quaternion:
	if axis == "yaw":
		return Quaternion(Vector3.UP, float(direction) * PI / 2.0)
	if axis == "roll":
		return Quaternion(Vector3.BACK, float(direction) * PI / 2.0)
	return Quaternion(Vector3.RIGHT, float(direction) * PI / 2.0)

func _rotation_candidate_axes(primary_axis: String) -> Array:
	if primary_axis == "yaw":
		return ["yaw", "tilt", "roll"]
	return ["tilt", "roll", "yaw"]

func _choose_orientation_rotation(primary_axis: String) -> Dictionary:
	var current_size := _current_item_oriented_size()
	var fallback: Dictionary = {}
	for raw_axis in _rotation_candidate_axes(primary_axis):
		var axis_name := str(raw_axis)
		var target_name := _orientation_axis_target(axis_name)
		if target_name == "":
			continue
		var target_index := _orientation_index_for(target_name)
		if target_index < 0:
			continue
		var entry: Dictionary = _game_orientations[target_index]
		var target_size: Vector3i = entry.get("size", Vector3i.ZERO)
		var candidate := {
			"axis": axis_name,
			"index": target_index,
			"target": target_name,
			"changes_size": target_size != current_size,
		}
		if bool(candidate["changes_size"]):
			return candidate
		if fallback.is_empty():
			fallback = candidate
	return fallback

func _rotate_orientation_axis(axis: String, direction: int = 1) -> void:
	if not _game_active or _game_waiting or _restart_confirm_open or _game_orientations.is_empty() or _current_game_item_id() == "":
		return
	var choice := _choose_orientation_rotation(axis)
	if choice.is_empty():
		return
	var chosen_axis := str(choice.get("axis", axis))
	_game_orientation_index = int(choice.get("index", 0))
	var delta_q := _orientation_axis_delta(chosen_axis, direction)
	_ghost_orientation_quat = (delta_q * _ghost_orientation_quat).normalized()
	_game_message = ""
	_update_hud()
	_refresh_game_preview_after_rotation()

func _refresh_game_preview_after_rotation() -> void:
	if _last_mouse_pos.x >= 0.0 and _last_mouse_pos.y >= 0.0 and not _dragging and not _is_mouse_over_ui(_last_mouse_pos):
		_update_game_hover(_last_mouse_pos, true)
	_update_game_preview()

func _prepare_current_game_item() -> void:
	if not _game_active:
		return
	var item := _current_game_item()
	if item.is_empty():
		_finish_game()
		return
	_populate_orientations(item)
	_click_candidate = false
	_dragging = false
	_game_origin = Vector3i.ZERO
	_set_game_move_enabled(true)
	_update_hud()
	if _last_mouse_pos.x >= 0.0 and _last_mouse_pos.y >= 0.0 and not _is_mouse_over_ui(_last_mouse_pos):
		_update_game_hover(_last_mouse_pos)
	_update_game_preview()

func _set_game_move_enabled(enabled: bool) -> void:
	var usable := enabled and _game_active and not _game_waiting and not _restart_confirm_open
	if not usable:
		_hide_game_ghost()

func _escape_bb(text: String) -> String:
	return text.replace("[", "[lb]")

func _on_game_place_pressed() -> void:
	if not _game_active or _game_waiting:
		return
	var pallet_id := _current_pallet_id()
	if pallet_id == "":
		return
	var item := _current_game_item()
	if item.is_empty():
		return
	var candidate := {
		"itemId": str(item["id"]),
		"palletId": pallet_id,
		"orientation": _current_orientation_name(),
		"origin": {
			"x": _game_origin.x,
			"y": _game_origin.y,
			"z": _game_origin.z,
		},
	}
	if _evaluate_game_candidate(candidate).get("valid", false) != true:
		return
	_game_pending_candidate = candidate
	var placements: Array = []
	for p in _game_placements:
		placements.append(p)
	placements.append(candidate)
	var layout_json := _game_layout_json(placements)
	_send_game_evaluation(layout_json, "game_move")

func _current_item_oriented_size() -> Vector3i:
	if _current_game_item_id() == "":
		return Vector3i.ZERO
	if _game_orientation_index < 0 or _game_orientation_index >= _game_orientations.size():
		return Vector3i.ZERO
	var entry: Dictionary = _game_orientations[_game_orientation_index]
	var size: Vector3i = entry.get("size", Vector3i.ZERO)
	return size

func _update_game_hover(mouse_pos: Vector2, allow_level_fallback: bool = true) -> void:
	if not _game_active or _game_waiting or _restart_confirm_open:
		return
	if _is_mouse_over_ui(mouse_pos):
		return
	var hit := _find_snap_surface(mouse_pos, allow_level_fallback)
	if hit.is_empty():
		return
	_select_game_pallet(str(hit.get("pallet_id", "")))
	_game_origin = Vector3i(int(hit.get("x", 0)), int(hit.get("y", 0)), int(hit.get("z", 0)))
	_update_game_preview()

func _game_find_any_level_valid(
	item: Dictionary,
	pallet: Dictionary,
	orientation: String,
	oriented: Vector3i,
	base_x: int,
	base_y: int,
	current_z: int,
	raw_x: float,
	raw_y: float,
	guides_x: Array,
	guides_y: Array,
	low_x: int,
	high_x: int,
	low_y: int,
	high_y: int) -> Dictionary:
	var pallet_id := str(pallet.get("id", ""))
	var levels: Array = [0]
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
		var top := int(round(float(other_box.get("max_z", 0)) / 10.0)) * 10
		if top > 0 and not levels.has(top):
			levels.append(top)
	var best: Dictionary = {}
	var best_dist := INF
	for raw_z in levels:
		var z := int(raw_z)
		if z == current_z:
			continue
		var found := _game_find_nearest_valid(
			item,
			pallet,
			orientation,
			oriented,
			base_x,
			base_y,
			z,
			raw_x,
			raw_y,
			guides_x,
			guides_y,
			low_x,
			high_x,
			low_y,
			high_y)
		if found.get("found", false) != true:
			continue
		var fx := float(int(found.get("x", 0))) - raw_x
		var fy := float(int(found.get("y", 0))) - raw_y
		var dist := fx * fx + fy * fy
		if dist < best_dist:
			best_dist = dist
			best = {
				"found": true,
				"x": int(found.get("x", 0)),
				"y": int(found.get("y", 0)),
				"z": z,
			}
	return best

func _find_snap_surface(mouse_pos: Vector2, allow_level_fallback: bool = true) -> Dictionary:
	if _pick_surfaces.is_empty():
		return {}
	var camera := get_viewport().get_camera_3d()
	if camera == null:
		return {}
	var ray_origin := camera.project_ray_origin(mouse_pos)
	var ray_dir := camera.project_ray_normal(mouse_pos)
	var active_pallet_id := _current_pallet_id()
	var active_info_raw = _pallet_render_info.get(active_pallet_id, null)
	var has_active_pallet := active_pallet_id != "" and typeof(active_info_raw) == TYPE_DICTIONARY
	var current_result := {
		"pallet_id": active_pallet_id,
		"x": _game_origin.x,
		"y": _game_origin.y,
		"z": _game_origin.z,
	}
	if ray_dir.y >= -0.0001:
		if has_active_pallet:
			return current_result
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
		if not has_active_pallet:
			return {}
		var t_plane := -ray_origin.y / ray_dir.y
		if t_plane <= 0.0:
			return current_result
		hit_point = ray_origin + ray_dir * t_plane
		var fallback_info: Dictionary = active_info_raw
		best_surface = {
			"pallet_id": active_pallet_id,
			"node_x": float(fallback_info.get("node_x", 0.0)),
			"width": float(fallback_info.get("width", 0.0)),
			"depth": float(fallback_info.get("depth", 0.0)),
			"top_mm": 0,
		}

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

	var current_item := _current_game_item()
	if not current_item.is_empty():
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
			var orientation_name := _current_orientation_name()
			var item_id := str(current_item.get("id", ""))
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
						"itemId": item_id,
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

		var pallet_for_search := _game_pallet_by_id(pallet_id)
		if not pallet_for_search.is_empty():
			var nearest := _game_find_nearest_valid(
				current_item,
				pallet_for_search,
				_current_orientation_name(),
				oriented,
				chosen_x,
				chosen_y,
				snapped_z,
				engine_x,
				engine_y,
				guides_x.keys(),
				guides_y.keys(),
				low_x,
				high_x,
				low_y,
				high_y)
			if nearest.get("found", false) == true:
				chosen_x = int(nearest.get("x", chosen_x))
				chosen_y = int(nearest.get("y", chosen_y))
			elif allow_level_fallback:
				var any_level := _game_find_any_level_valid(
					current_item,
					pallet_for_search,
					_current_orientation_name(),
					oriented,
					chosen_x,
					chosen_y,
					snapped_z,
					engine_x,
					engine_y,
					guides_x.keys(),
					guides_y.keys(),
					low_x,
					high_x,
					low_y,
					high_y)
				if any_level.get("found", false) == true:
					chosen_x = int(any_level.get("x", chosen_x))
					chosen_y = int(any_level.get("y", chosen_y))
					snapped_z = int(any_level.get("z", snapped_z))
	return {
		"pallet_id": pallet_id,
		"x": chosen_x,
		"y": chosen_y,
		"z": snapped_z,
	}

func _update_game_preview() -> void:
	var item := _current_game_item()
	if not _game_active or _game_waiting or _restart_confirm_open or item.is_empty():
		_hide_game_ghost()
		return
	var pallet_id := _current_pallet_id()
	if pallet_id == "":
		_hide_game_ghost()
		return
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
	var x := _game_origin.x
	var y := _game_origin.y
	var z := _game_origin.z
	var orientation_name := _current_orientation_name()
	_game_preview_valid = _evaluate_game_candidate({
		"itemId": str(item.get("id", "")),
		"palletId": pallet_id,
		"orientation": orientation_name,
		"origin": {"x": x, "y": y, "z": z},
	}).get("valid", false) == true
	if _game_ghost_material != null:
		if _game_preview_valid:
			_game_ghost_material.albedo_color = Color(0.25, 0.90, 0.50, 0.45)
		else:
			_game_ghost_material.albedo_color = Color(0.95, 0.28, 0.24, 0.45)
	var ghost_box := _game_ghost.mesh as BoxMesh
	if ghost_box != null:
		var base_w := float(item.get("width", oriented.x)) * MM
		var base_h := float(item.get("height", oriented.z)) * MM
		var base_d := float(item.get("depth", oriented.y)) * MM
		ghost_box.size = Vector3(
			maxf(0.001, base_w - 0.004),
			maxf(0.001, base_h - 0.004),
			maxf(0.001, base_d - 0.004))
	_ghost_target_position = Vector3(
		node_x + (float(x) + float(oriented.x) / 2.0 - pallet_width / 2.0) * MM,
		(float(z) + float(oriented.z) / 2.0) * MM,
		(float(y) + float(oriented.y) / 2.0 - pallet_depth / 2.0) * MM)
	_ghost_target_quaternion = _ghost_orientation_quat
	if not _game_ghost.visible:
		_game_ghost.position = _ghost_target_position
		_game_ghost.quaternion = _ghost_target_quaternion
		_game_ghost.visible = true

func _hide_game_ghost() -> void:
	if _game_ghost != null:
		_game_ghost.visible = false
	_game_preview_valid = false

func _handle_game_start_response(response: Dictionary) -> void:
	_game_waiting = false
	_game_timer_started = true
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_message = "Ошибка запуска игры: %s" % msg
		_set_game_move_enabled(true)
		_update_hud()
		if _autotest:
			_autotest_fail(_game_message)
		return
	_render_response(response)
	_prepare_current_game_item()
	if _autotest:
		_on_game_place_pressed()

func _send_game_evaluation(layout_json: String, action: String) -> void:
	var host_path := _resolve_host_path()
	if host_path == "":
		_game_waiting = false
		var missing_message := "Не найден хост Compacty. Соберите его: dotnet build Compacty.slnx -c Release"
		if action == "game_finish":
			_handle_finish_failure(missing_message)
			return
		_game_message = missing_message
		_set_game_move_enabled(true)
		_update_hud()
		if _autotest:
			_autotest_fail(_game_message)
		return
	_pending_action = action
	_game_waiting = true
	_set_game_move_enabled(false)
	if _game_active:
		_update_hud()
	var ok: bool = _client.evaluate_layout(_game_request_text, layout_json, host_path, 30.0)
	if not ok and _pending_action == action:
		_pending_action = ""
		_game_waiting = false
		if action == "game_finish":
			_handle_finish_failure("Не удалось запустить подсчёт результата.")
			return
		_game_message = "Не удалось запустить проверку хода."
		_set_game_move_enabled(true)
		_update_hud()
		if _autotest:
			_autotest_fail(_game_message)

func _handle_finish_failure(message: String) -> void:
	_game_waiting = false
	_game_finished = true
	_game_manual_layout_response = {}
	_game_auto_layout_response = {}
	_showing_auto_layout = false
	_clear_layout_diff_ids()
	_diff_render_ids = {}
	_refresh_layout_toggle()
	_refresh_diff_controls()
	_show_finish_card("Ошибка подсчёта", "", message, "", "", "", true)
	if _autotest:
		_autotest_fail(message)

func _handle_game_move_response(response: Dictionary) -> void:
	_game_waiting = false
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_message = "Ошибка хоста: %s" % msg
		_game_pending_candidate = {}
		_set_game_move_enabled(true)
		_update_hud()
		if _autotest:
			_autotest_fail(_game_message)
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
		_update_hud()
		if _autotest:
			_autotest_fail(_game_message)
		return

	var candidate: Dictionary = _game_pending_candidate
	var candidate_item_id := str(candidate.get("itemId", ""))
	var was_pending_replacement := _game_pending_replacement_id != "" and candidate_item_id == _game_pending_replacement_id
	_game_placements.append(candidate)
	_game_pending_candidate = {}
	_game_message = ""
	if was_pending_replacement:
		_game_pending_replacement_id = ""
	else:
		_game_current_index += 1
	_render_response(response)
	if _autotest:
		_autotest_pass()
		return
	if _current_game_item_id() == "":
		_finish_game()
	else:
		_prepare_current_game_item()

func _finish_game() -> void:
	if not _game_active:
		return
	_game_active = false
	_game_waiting = true
	_game_timer_started = false
	_game_final_elapsed_ms = int(round(_game_elapsed_sec * 1000.0))
	_game_message = ""
	_game_manual_layout_response = {}
	_game_auto_layout_response = {}
	_showing_auto_layout = false
	_refresh_layout_toggle()
	_click_candidate = false
	_dragging = false
	_rmb_down = false
	_set_removal_highlight("")
	_set_game_move_enabled(false)
	_set_hud_visible(false)
	_show_finish_card("Подсчёт результата…", "", "", "", "", "", false)
	var layout_json := _game_layout_json(_game_placements)
	_send_game_evaluation(layout_json, "game_finish")

func _handle_game_finish_response(response: Dictionary) -> void:
	_game_waiting = false
	_game_pending_candidate = {}
	_game_finished = true
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_manual_layout_response = {}
		_game_auto_layout_response = {}
		_showing_auto_layout = false
		_clear_layout_diff_ids()
		_diff_render_ids = {}
		_refresh_layout_toggle()
		_refresh_diff_controls()
		_show_finish_card("Ошибка подсчёта", "", msg, "", "", "", true)
		if _autotest:
			_autotest_fail(msg)
		return

	_game_manual_layout_response = response
	_game_auto_layout_response = {}
	_showing_auto_layout = false
	_clear_layout_diff_ids()
	_diff_highlight_enabled = true
	_refresh_layout_toggle()
	_refresh_diff_controls()
	_render_response(response)
	var eval_raw = response.get("evaluation", null)
	var eval: Dictionary = eval_raw if typeof(eval_raw) == TYPE_DICTIONARY else {}
	var score := _compute_game_score(eval, _game_final_elapsed_ms)
	var is_new_record := _save_game_record(_game_record_key, score, eval, _game_final_elapsed_ms)
	_game_finish_score = score
	_game_active = false
	var score_text := "Очки: %d" % score
	var status := str(eval.get("status", ""))
	var victory := "Победа: да (Solved)" if status == "Solved" else "Победа: нет (%s)" % status
	var gates_text := "пройдены" if eval.get("withinToleranceGates", false) == true else "не пройдены"
	var details := "Время: %.2f с · размещено: %d / %d · ворота: %s" % [
		float(_game_final_elapsed_ms) / 1000.0,
		int(eval.get("placedCount", 0)),
		int(eval.get("totalItemCount", 0)),
		gates_text,
	]
	var record_suffix := " — новый рекорд!" if is_new_record else ""
	var record_text := "Рекорд: %s%s" % [_record_text_for(_game_record_key), record_suffix]
	_show_finish_card(
		"Игра завершена",
		score_text,
		victory,
		details,
		record_text,
		"Авторасчёт: считаю…",
		false)
	_launch_game_auto_compare()

func _launch_game_auto_compare() -> void:
	var host_path := _resolve_host_path()
	if host_path == "":
		_game_auto_layout_response = {}
		_showing_auto_layout = false
		_clear_layout_diff_ids()
		_refresh_layout_toggle()
		_refresh_diff_controls()
		_finish_auto_label.text = "Авторасчёт: недоступен (хост не найден)"
		_set_finish_buttons_enabled(true)
		_layout_ui()
		return
	_pending_action = "game_compare"
	_game_compare_started_ms = Time.get_ticks_msec()
	var ok: bool = _client.solve(_game_request_text, host_path, 15.0, AUTO_COMPARE_SPEC)
	if not ok and _pending_action == "game_compare":
		_pending_action = ""
		_game_auto_layout_response = {}
		_showing_auto_layout = false
		_clear_layout_diff_ids()
		_refresh_layout_toggle()
		_refresh_diff_controls()
		_finish_auto_label.text = "Авторасчёт: ошибка запуска"
		_set_finish_buttons_enabled(true)
		_layout_ui()

func _handle_game_compare_response(response: Dictionary) -> void:
	var elapsed_ms := maxi(0, Time.get_ticks_msec() - _game_compare_started_ms)
	_set_finish_buttons_enabled(true)
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_game_auto_layout_response = {}
		_showing_auto_layout = false
		_clear_layout_diff_ids()
		_diff_render_ids = {}
		_refresh_layout_toggle()
		_refresh_diff_controls()
		_finish_auto_label.text = "Авторасчёт: ошибка — %s" % msg
		_layout_ui()
		return
	_game_auto_layout_response = response
	_showing_auto_layout = false
	_recompute_layout_diff()
	_refresh_layout_toggle()
	_refresh_diff_controls()
	_render_finish_layout()
	var eval_raw = response.get("evaluation", null)
	var eval: Dictionary = eval_raw if typeof(eval_raw) == TYPE_DICTIONARY else {}
	var auto_score := _compute_game_score(eval, elapsed_ms)
	var status := str(eval.get("status", ""))
	var placed := int(eval.get("placedCount", 0))
	var total := int(eval.get("totalItemCount", 0))
	var diff: int = _game_finish_score - auto_score
	var compare_text := ""
	if diff > 0:
		compare_text = "Разница: +%d — ручная укладка лучше авторасчёта" % diff
	elif diff < 0:
		compare_text = "Разница: %d — авторасчёт лучше на %d" % [diff, -diff]
	else:
		compare_text = "Разница: 0 — ничья с авторасчётом"
	_finish_auto_label.text = "Авторасчёт [%s]: %d очков · %s · %d/%d\n%s" % [
		AUTO_COMPARE_LABEL,
		auto_score,
		status,
		placed,
		total,
		compare_text,
	]
	_apply_finish_card_mode()
	_layout_ui()

func _update_hud() -> void:
	if _item_label == null:
		return
	var current_item := _current_game_item()
	if not current_item.is_empty():
		if _game_pending_replacement_id != "":
			_item_label.text = "Верните товар: %s · %d×%d×%d мм" % [
				str(current_item.get("id", "")),
				int(current_item.get("width", 0)),
				int(current_item.get("depth", 0)),
				int(current_item.get("height", 0)),
			]
		else:
			_item_label.text = "Товар %d / %d: %s · %d×%d×%d мм" % [
				_game_current_index + 1,
				_game_items.size(),
				str(current_item.get("id", "")),
				int(current_item.get("width", 0)),
				int(current_item.get("depth", 0)),
				int(current_item.get("height", 0)),
			]
	elif not _game_items.is_empty():
		_item_label.text = "Все товары размещены"
	else:
		_item_label.text = "Набор не загружен"
	if _time_label != null:
		_time_label.text = "Время: %.1f с" % _game_elapsed_sec
	if _placed_label != null:
		_placed_label.text = "Размещено: %d / %d" % [_game_placements.size(), _game_items.size()]
	if _record_label != null:
		var record_score := _record_score_for(_game_record_key)
		_record_label.text = "Рекорд: —" if record_score < 0 else "Рекорд: %d очков" % record_score
	if _message_label != null:
		var message := _game_message
		if _game_waiting and _game_active and message == "":
			message = "Проверка хода…"
		_message_label.text = message
		_message_label.visible = message != ""
	if _hud_panel != null:
		_layout_ui()

func _record_score_for(key: String) -> int:
	if not _game_records.has(key):
		return -1
	var raw = _game_records[key]
	if typeof(raw) == TYPE_DICTIONARY:
		return int(raw.get("score", -1))
	return -1

func _on_solve_succeeded(response: Dictionary) -> void:
	var action := _pending_action
	_pending_action = ""
	if action == "game_start":
		_handle_game_start_response(response)
		return
	if action == "game_move":
		_handle_game_move_response(response)
		return
	if action == "game_finish":
		_handle_game_finish_response(response)
		return
	if action == "game_compare":
		_handle_game_compare_response(response)

func _on_solve_failed(message: String) -> void:
	var action := _pending_action
	_pending_action = ""
	if action == "game_start":
		_game_waiting = false
		_game_timer_started = true
		_game_message = "Ошибка запуска игры: %s" % message
		_set_game_move_enabled(true)
		_update_hud()
		if _autotest:
			_autotest_fail(message)
		return
	if action == "game_move":
		_game_waiting = false
		_game_message = "Ошибка хоста: %s" % message
		_game_pending_candidate = {}
		_set_game_move_enabled(true)
		_update_hud()
		if _autotest:
			_autotest_fail(message)
		return
	if action == "game_finish":
		_handle_finish_failure(message)
		return
	if action == "game_compare":
		_game_auto_layout_response = {}
		_showing_auto_layout = false
		_clear_layout_diff_ids()
		_diff_render_ids = {}
		_refresh_layout_toggle()
		_refresh_diff_controls()
		_finish_auto_label.text = "Авторасчёт: ошибка — %s" % message
		_set_finish_buttons_enabled(true)
		_layout_ui()

func _on_play_again_pressed() -> void:
	if _client.is_running() or _game_waiting:
		return
	if _game_request_text != "":
		if not _start_game_from_text(_game_request_text, _game_record_key):
			_show_message("Не удалось начать игру заново: проверьте JSON-запрос.")
	else:
		_load_initial_game()

func _on_restart_pressed() -> void:
	if _client.is_running() or _game_waiting:
		return
	if _game_request_text != "":
		if not _start_game_from_text(_game_request_text, _game_record_key):
			_show_message("Не удалось начать игру заново: проверьте JSON-запрос.")
	else:
		_load_initial_game()

func _open_restart_confirmation() -> void:
	if _restart_confirm_panel == null or _restart_confirm_open:
		return
	if not _game_active or _game_waiting or _game_finished or _client.is_running():
		return
	_restart_confirm_open = true
	_rmb_down = false
	_set_removal_highlight("")
	_click_candidate = false
	_dragging = false
	_hide_game_ghost()
	_restart_confirm_panel.visible = true
	_layout_ui()

func _close_restart_confirmation() -> void:
	if not _restart_confirm_open:
		return
	_restart_confirm_open = false
	if _restart_confirm_panel != null:
		_restart_confirm_panel.visible = false
	_layout_ui()

func _cancel_restart_confirmation() -> void:
	if not _restart_confirm_open:
		return
	_close_restart_confirmation()
	_update_game_preview()

func _confirm_restart() -> void:
	if not _restart_confirm_open:
		return
	_close_restart_confirmation()
	_on_restart_pressed()
	if _game_active and not _game_waiting:
		_update_game_preview()

func _clear_layout() -> void:
	_clear_removal_highlight()
	_hide_game_ghost()
	for child in _root_3d.get_children():
		child.queue_free()
	_pick_surfaces = []
	_pallet_render_info = {}
	_item_mesh_nodes = {}
	_item_mesh_materials = {}
	_diff_render_ids = {}

func _render_response(response: Dictionary, diff_ids: Dictionary = {}) -> void:
	_clear_layout()
	if response.get("ok", false) != true:
		var err = response.get("error", {})
		var msg := str(err.get("message", "Unknown host error")) if typeof(err) == TYPE_DICTIONARY else "Unknown host error"
		_show_message(msg)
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
	for raw_type_id in _game_types.keys():
		type_color_map[str(raw_type_id)] = TYPE_COLORS[next_color % TYPE_COLORS.size()]
		next_color += 1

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
			var placement_dict: Dictionary = pl
			var render_item_id := str(placement_dict.get("itemId", ""))
			_add_box(pallet_node, pl, pw, pd, color, diff_ids.has(render_item_id))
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
					"item_id": str(placement_dict.get("itemId", "")),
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

	if _game_active:
		_update_game_preview()

func _is_mouse_over_ui(mouse_pos: Vector2) -> bool:
	if _hud_panel != null and _hud_panel.visible and _hud_panel.get_global_rect().has_point(mouse_pos):
		return true
	if _legend_panel != null and _legend_panel.visible and _legend_panel.get_global_rect().has_point(mouse_pos):
		return true
	if _finish_panel != null and _finish_panel.visible and _finish_panel.get_global_rect().has_point(mouse_pos):
		return true
	if _restart_confirm_panel != null and _restart_confirm_panel.visible and _restart_confirm_panel.get_global_rect().has_point(mouse_pos):
		return true
	return false

func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		_last_mouse_pos = mb.position
		if mb.button_index == MOUSE_BUTTON_LEFT:
			if _game_active and not _restart_confirm_open:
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
				_dragging = mb.pressed and not _restart_confirm_open
		elif mb.button_index == MOUSE_BUTTON_RIGHT:
			if mb.pressed:
				if _game_active and not _game_waiting and not _restart_confirm_open and not _is_mouse_over_ui(mb.position):
					_rmb_down = true
					_update_removal_hover(mb.position)
			elif _rmb_down:
				_rmb_down = false
				_set_removal_highlight("")
				_on_scene_right_clicked(mb.position)
		elif mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_orbit_distance = max(1.5, _orbit_distance - 0.3)
			_update_camera()
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_orbit_distance = min(12.0, _orbit_distance + 0.3)
			_update_camera()
	elif event is InputEventMouseMotion:
		var mm := event as InputEventMouseMotion
		_last_mouse_pos = mm.position
		if _dragging:
			if _game_active:
				_dragged_distance += mm.relative.length()
			_orbit_yaw -= mm.relative.x * 0.005
			_orbit_pitch = clamp(_orbit_pitch + mm.relative.y * 0.005, -0.2, 1.2)
			_auto_rotate = false
			_update_camera()
		elif _rmb_down:
			_update_removal_hover(mm.position)
		elif _game_active and not _game_waiting and not _restart_confirm_open:
			_update_game_hover(mm.position)
	elif event is InputEventKey:
		var key_event := event as InputEventKey
		if not key_event.pressed or key_event.echo:
			return
		if _restart_confirm_open:
			if key_event.keycode == KEY_ESCAPE or key_event.physical_keycode == KEY_ESCAPE:
				_cancel_restart_confirmation()
			elif key_event.keycode == KEY_ENTER or key_event.physical_keycode == KEY_ENTER or key_event.keycode == KEY_KP_ENTER or key_event.physical_keycode == KEY_KP_ENTER:
				_confirm_restart()
			get_viewport().set_input_as_handled()
			return
		if _game_active and not _game_waiting:
			if key_event.keycode == KEY_R or key_event.physical_keycode == KEY_R:
				_open_restart_confirmation()
				get_viewport().set_input_as_handled()
			elif key_event.keycode == KEY_Q or key_event.physical_keycode == KEY_Q:
				if key_event.shift_pressed:
					_rotate_orientation_axis("yaw", -1)
				else:
					_rotate_orientation_axis("tilt", -1)
				get_viewport().set_input_as_handled()
			elif key_event.keycode == KEY_E or key_event.physical_keycode == KEY_E:
				if key_event.shift_pressed:
					_rotate_orientation_axis("yaw", 1)
				else:
					_rotate_orientation_axis("tilt", 1)
				get_viewport().set_input_as_handled()

func _process(delta: float) -> void:
	if _auto_rotate and not _dragging and not _rmb_down and not _restart_confirm_open and not _is_mouse_over_ui(get_viewport().get_mouse_position()):
		_orbit_yaw += delta * 0.15
		_update_camera()
	if _game_ghost != null and _game_ghost.visible:
		var pos_alpha := clampf(1.0 - exp(-GHOST_MOVE_SPEED * delta), 0.0, 1.0)
		_game_ghost.position = _game_ghost.position.lerp(_ghost_target_position, pos_alpha)
		var rot_alpha := clampf(1.0 - exp(-GHOST_ROTATE_SPEED * delta), 0.0, 1.0)
		_game_ghost.quaternion = _game_ghost.quaternion.slerp(_ghost_target_quaternion, rot_alpha)
	if _game_active and _game_timer_started and not _restart_confirm_open:
		_game_elapsed_sec += delta
		var tenth := int(_game_elapsed_sec * 10.0)
		if tenth != _game_last_timer_tenth:
			_game_last_timer_tenth = tenth
			if _time_label != null:
				_time_label.text = "Время: %.1f с" % _game_elapsed_sec
