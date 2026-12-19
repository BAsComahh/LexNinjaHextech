extends SceneTree

const MOD := "LexNinjaHextech"
const ART := {
	"SheBuJin": "img/cards_Ninja/SheBuJin.png",
	"OhZombie": "img/cards_Ninja/OhZombie.png",
	"PeaShooter84": "img/powers_Ninja/PeaShooter84.png",
	"Zombie84": "img/powers_Ninja/Zombie84.png",
}
const LANGUAGES := ["eng", "zhs"]
const TABLES := ["relics", "cards", "powers", "settings_ui", "relic_collection"]

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() < 1 or args.size() > 2:
		push_error("Expected output PCK path and optionally the original LexNinja JAR")
		quit(1)
		return
	var pack := PCKPacker.new()
	var output := args[0]
	var jar_path := args[1] if args.size() == 2 else ""
	quit(0 if build_pack(pack, output, jar_path) else 1)

func build_pack(pack: PCKPacker, output: String, jar_path: String) -> bool:
	if not check(pack.pck_start(output, 32), "open " + output):
		return false
	for language in LANGUAGES:
		for table in TABLES:
			var path := "res://%s/localization/%s/%s.json" % [MOD, language, table]
			if not check(pack.add_file(path, ProjectSettings.globalize_path(path)), "pack " + path):
				return false
	for name in ART:
		var asset := "res://%s/art/%s" % [MOD, name]
		if not add_texture(pack, asset + ".res", Image.load_from_file(asset + ".png")):
			return false
	if not jar_path.is_empty() and not add_original_art(pack, jar_path):
		return false
	return check(pack.flush(), "write " + output)

func add_original_art(pack: PCKPacker, jar_path: String) -> bool:
	var jar := ZIPReader.new()
	if not check(jar.open(jar_path), "open " + jar_path):
		return false
	for name in ART:
		var path: String = ART[name]
		var image := Image.new()
		if not jar.file_exists(path):
			push_error("Missing original art: " + path)
			return false
		if not check(image.load_png_from_buffer(jar.read_file(path)), "decode " + path):
			return false
		if not add_texture(pack, "res://%s/original/%s.res" % [MOD, name], image):
			return false
	jar.close()
	return true

func add_texture(pack: PCKPacker, destination: String, image: Image) -> bool:
	if image == null or image.is_empty():
		push_error("Invalid texture: " + destination)
		return false
	if not check(DirAccess.make_dir_recursive_absolute("res://.godot"), "create pack staging directory"):
		return false
	var source := "res://.godot/" + destination.trim_prefix("res://").replace("/", "_")
	if not check(ResourceSaver.save(ImageTexture.create_from_image(image), source, ResourceSaver.FLAG_COMPRESS),
			"save " + destination):
		return false
	return check(pack.add_file(destination, ProjectSettings.globalize_path(source)), "pack " + destination)

func check(error: Error, action: String) -> bool:
	if error == OK:
		return true
	push_error("Could not %s: %s" % [action, error_string(error)])
	return false
