extends Node

signal solve_succeeded(response: Dictionary)
signal solve_failed(message: String)

var _pid: int = -1
var _request_path: String = ""
var _layout_path: String = ""
var _response_path: String = ""
var _elapsed: float = 0.0
var _timeout_sec: float = 30.0
var _active: bool = false
var last_response_text: String = ""

func is_running() -> bool:
	return _active

func cancel() -> void:
	if not _active:
		return
	if _pid > 0 and OS.is_process_running(_pid):
		OS.kill(_pid)
	_cleanup_files()
	_active = false
	_pid = -1
	solve_failed.emit("Cancelled by user.")

func solve(request_text: String, host_path: String, timeout_sec := 30.0, optimizer_spec := "") -> bool:
	return _start(request_text, host_path, timeout_sec, optimizer_spec, "")

func evaluate_layout(request_text: String, layout_text: String, host_path: String, timeout_sec := 30.0) -> bool:
	return _start(request_text, host_path, timeout_sec, "", layout_text)

func _start(
	request_text: String,
	host_path: String,
	timeout_sec: float,
	optimizer_spec: String,
	layout_text: String) -> bool:
	if _active:
		solve_failed.emit("Solver is already running.")
		return false
	if host_path.strip_edges() == "":
		solve_failed.emit("Host path is empty.")
		return false
	if not FileAccess.file_exists(host_path):
		# FileAccess.file_exists can be false for executables in some cases; also check absolute path.
		if not FileAccess.file_exists(ProjectSettings.globalize_path(host_path)):
			# fall through to create_process which will fail with a clear error if missing
			pass

	var dir_path := OS.get_temp_dir().path_join("compacty_godot_demo")
	var mk_err := DirAccess.make_dir_recursive_absolute(dir_path)
	if mk_err != OK and not DirAccess.dir_exists_absolute(dir_path):
		solve_failed.emit("Cannot create temp directory: %s (error %s)" % [dir_path, mk_err])
		return false

	var stamp := str(Time.get_ticks_usec()) + "_" + str(randi())
	_request_path = dir_path.path_join("request_%s.json" % stamp)
	_response_path = dir_path.path_join("response_%s.json" % stamp)
	_timeout_sec = timeout_sec
	_elapsed = 0.0
	last_response_text = ""

	var req_file := FileAccess.open(_request_path, FileAccess.WRITE)
	if req_file == null:
		_cleanup_files()
		solve_failed.emit("Cannot write request file: %s" % _request_path)
		return false
	req_file.store_string(request_text)
	req_file.close()

	# Remove stale response.
	if FileAccess.file_exists(_response_path):
		DirAccess.remove_absolute(_response_path)

	var host_args := PackedStringArray([_request_path, _response_path])
	var optimizer := optimizer_spec.strip_edges()
	if optimizer != "":
		host_args.append("--optimizer")
		host_args.append(optimizer)
	if layout_text != "":
		_layout_path = dir_path.path_join("layout_%s.json" % stamp)
		var layout_file := FileAccess.open(_layout_path, FileAccess.WRITE)
		if layout_file == null:
			_cleanup_files()
			solve_failed.emit("Cannot write layout file: %s" % _layout_path)
			return false
		layout_file.store_string(layout_text)
		layout_file.close()
		host_args.append("--layout")
		host_args.append(_layout_path)
	_pid = OS.create_process(host_path, host_args)
	if _pid <= 0:
		_cleanup_files()
		_active = false
		_pid = -1
		solve_failed.emit("Cannot start host process: %s" % host_path)
		return false

	_active = true
	return true

func _process(delta: float) -> void:
	if not _active:
		return
	_elapsed += delta
	if _pid > 0 and OS.is_process_running(_pid):
		if _elapsed > _timeout_sec:
			OS.kill(_pid)
			_cleanup_files()
			_active = false
			_pid = -1
			solve_failed.emit("Host timed out after %.1f s." % _timeout_sec)
		return

	# Process finished.
	_active = false
	_pid = -1
	_finish()

func _finish() -> void:
	if not FileAccess.file_exists(_response_path):
		_cleanup_files()
		solve_failed.emit("Host did not produce a response file.")
		return
	var text := FileAccess.get_file_as_string(_response_path)
	_cleanup_files()
	last_response_text = text
	var parsed = JSON.parse_string(text)
	if typeof(parsed) != TYPE_DICTIONARY:
		solve_failed.emit("Host returned invalid JSON response.")
		return
	solve_succeeded.emit(parsed)

func _cleanup_files() -> void:
	if _request_path != "" and FileAccess.file_exists(_request_path):
		DirAccess.remove_absolute(_request_path)
	if _layout_path != "" and FileAccess.file_exists(_layout_path):
		DirAccess.remove_absolute(_layout_path)
	if _response_path != "" and FileAccess.file_exists(_response_path):
		DirAccess.remove_absolute(_response_path)
	_request_path = ""
	_layout_path = ""
	_response_path = ""
