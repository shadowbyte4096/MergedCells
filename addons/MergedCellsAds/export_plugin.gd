@tool
extends EditorPlugin

# Stands in for the AdMob plugin's own editor tools, which download files during an export, rewrite project.godot and add C#
# that would compile into the game. Its Android libraries, in addons/admob, are as released

var export_plugin: AdsExportPlugin


func _enter_tree():
	export_plugin = AdsExportPlugin.new()
	add_export_plugin(export_plugin)


func _exit_tree():
	remove_export_plugin(export_plugin)
	export_plugin = null


class AdsExportPlugin extends EditorExportPlugin:
	const LIBRARIES := preload("res://addons/admob/android/bin/ads/poing_godot_admob_ads.gd")

	# Every ad is tagged as for a player under the age of consent, so none uses the advertising ID. The second name is a
	# mistake in the plugin's manifest, and the third is for mobile network details the ads don't need
	const UNUSED_PERMISSIONS := [
		"com.google.android.gms.permission.AD_ID",
		"android.permission.AD_ID",
		"android.permission.READ_BASIC_PHONE_STATE",
	]

	var _libraries := LIBRARIES.new()

	func _get_name():
		return "MergedCellsAds"

	func _supports_platform(platform):
		return platform is EditorExportPlatformAndroid

	func _get_android_libraries(platform, debug):
		return _libraries._get_android_libraries(platform, debug)

	func _get_android_dependencies(platform, debug):
		return _libraries._get_android_dependencies(platform, debug)

	func _get_android_manifest_element_contents(_platform, _debug):
		var lines := PackedStringArray()
		for permission in UNUSED_PERMISSIONS:
			lines.append('    <uses-permission android:name="%s" tools:node="remove" />' % permission)
		return "\n".join(lines) + "\n"

	func _get_android_manifest_application_element_contents(_platform, _debug):
		var config: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://config/game_config.json"))
		return '        <meta-data android:name="com.google.android.gms.ads.APPLICATION_ID" android:value="%s" />\n' % config["ads"]["app"]
