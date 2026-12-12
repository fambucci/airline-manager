extends SceneTree
# Writes the licences of Godot and the libraries inside it (they must travel with the game).
func _init():
	var out := FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	out.store_line("This game is built with Godot Engine (https://godotengine.org/license).\n")
	out.store_line(Engine.get_license_text())
	for c in Engine.get_copyright_info():
		out.store_line("\n" + c.name)
		for p in c.parts:
			out.store_line("  (c) " + ", ".join(p.copyright) + " - " + p.license)
	var lic := Engine.get_license_info()
	for k in lic:
		out.store_line("\n==== " + k + " ====\n" + lic[k])
	out.close()
	quit()
