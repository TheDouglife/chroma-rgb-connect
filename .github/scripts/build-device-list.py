"""Builds docs/devices.json, the website's hardware search, from the app's own brand and device lists."""
import json
import pathlib
import re

root = pathlib.Path(__file__).resolve().parents[2]
entities = root / "src/Service/Lighting/Entities"
text = r'"((?:[^"\\]|\\.)*)"'


def unescape(value):
    return value.replace('\\"', '"').replace("\\\\", "\\")


brands = {}
for number, name, flags in re.findall(
    r"new\(\) \{ Id = (\d+), Name = " + text + r"([^}]*)\}",
    (entities / "DeviceVendor.cs").read_text("utf-8-sig"),
):
    if "Hidden = true" not in flags:
        brands[number] = {"name": unescape(name), "risk": "Dangerous = true" in flags, "devices": []}

for number, name in re.findall(
    r"new\(\) \{ VendorId = (\d+), Name = " + text,
    (entities / "DeviceDetector.cs").read_text("utf-8-sig"),
):
    if number in brands:
        brands[number]["devices"].append(unescape(name))

result = sorted(brands.values(), key=lambda brand: brand["name"].lower())
devices = sum(len(brand["devices"]) for brand in result)
if not result or not devices:
    raise SystemExit("No brands or devices found. Did the format of the entity files change?")

for brand in result:
    brand["devices"].sort(key=str.lower)

(root / "docs/devices.json").write_text(
    json.dumps(result, ensure_ascii=False, separators=(",", ":")) + "\n", "utf-8"
)
print(f"{len(result)} brands, {devices} devices")
