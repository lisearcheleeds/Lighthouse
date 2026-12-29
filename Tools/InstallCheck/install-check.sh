#!/usr/bin/env bash
# Installs the packages into empty projects, generates scenes and dialogs from the default templates
# and checks that everything compiles. Also follows the setup guide and plays the result.
# See README.md in this folder.
#
# usage: install-check.sh [variant...]     (default: all variants)
#   UNITY     Unity executable (default: the Unity Hub installation of the version that Client uses)
#   TEMPLATE  archive of the Universal 3D template (default: the one of the Unity installation)
#   WORK_DIR  folder for the projects and logs (default: a new temporary folder). Keep it short on Windows.
#   JOBS      number of variants to check at the same time (default: 2)
#   UNITYPACKAGE  file that the variant "assets" imports (default: none, the folders are copied)
set -u

ALL_VARIANTS="core dialog addressable animation inputlayer texttable all assets guide guide-core guide-dialog"

TOOL_DIR="$(cd "$(dirname "$0")" && pwd)"
CLIENT_DIR="$(cd "$TOOL_DIR/../../Client" && pwd)"
GUIDE_DIR="$(cd "$TOOL_DIR/../../Docs/en/setup" && pwd)"

# "Core" is Lighthouse, the others are folders of LighthouseExtends.
packages_of() {
  case "$1" in
    core)        echo Core ;;
    dialog)      echo Core UIComponent ScreenStack ;;
    addressable) echo Addressable ;;
    animation)   echo Animation ;;
    inputlayer)  echo InputLayer ;;
    texttable)   echo Language TextTable ;;
    guide-core)  echo Core UIComponent ;;
    guide-dialog) echo Core UIComponent InputLayer ScreenStack ;;
    all|assets|guide) echo Core Addressable Animation Font InputLayer Language ScreenStack TextMeshPro TextTable UIComponent ;;
    *)           return 1 ;;
  esac
}

is_guide() {
  case "$1" in guide*) return 0 ;; *) return 1 ;; esac
}

has_package() {
  case " $(packages_of "$1") " in *" $2 "*) return 0 ;; *) return 1 ;; esac
}

source_dir() {
  if [ "$1" = Core ]; then echo "$CLIENT_DIR/Assets/Lighthouse"; else echo "$CLIENT_DIR/Assets/LighthouseExtends/$1"; fi
}

# "name version" lines from the dependencies of a package.json
dependencies_in() {
  sed -n '/"dependencies"/,/}/p' "$1" | sed -n 's/^ *"\([^"]*\)": *"\([^"]*\)".*$/\1 \2/p'
}

find_template() {
  local folder candidate
  folder="$(dirname "$UNITY")"
  for candidate in "$folder/Data" "$folder/../Resources"; do
    candidate="$(ls "$candidate"/{,Resources/}PackageManager/ProjectTemplates/com.unity.template.3d-cross-platform-*.tgz 2> /dev/null | head -1)"
    if [ -n "$candidate" ]; then echo "$candidate"; return; fi
  done
}

# Packs a package the way a registry does. Unity then treats it as read-only, like an installed release.
pack() {
  local staging="$WORK_DIR/packages/$1"
  mkdir -p "$staging"
  cp -R "$(source_dir "$1")" "$staging/package"
  tar -czf "$staging.tgz" -C "$staging" package
  rm -rf "$staging"
}

# "name version" lines of everything the variant puts into manifest.json
manifest_dependencies() {
  local package name
  for package in $(packages_of "$1"); do
    if [ "$1" = assets ]; then
      # A .unitypackage carries no dependencies. The project has to declare those of every package.
      dependencies_in "$(source_dir "$package")/package.json" | grep -v '^com\.lisearcheleeds\.'
    else
      name="$(sed -n 's/^ *"name": *"\(com[^"]*\)".*$/\1/p' "$(source_dir "$package")/package.json")"
      echo "$name file:../../packages/$package.tgz"
    fi
  done
  # com.cysharp.r3 is only the Unity part of R3. The library itself comes from NuGet.
  if has_package "$1" Language; then echo "org.nuget.r3 1.3.0"; fi
}

# The guide starts from the Universal 3D template, the other variants start from nothing.
# Like Unity Hub, this lets Unity replace the package versions of the template with those of the editor.
create_template_project() {
  if [ -z "$TEMPLATE" ]; then echo "The Universal 3D template was not found. Set TEMPLATE to the path of the archive."; return 1; fi
  "$UNITY" -batchmode -nographics -quit --burst-disable-compilation \
    -createProject "$WORK_DIR/template" -cloneFromTemplate "$TEMPLATE" -logFile "$WORK_DIR/template.log"
}

create_project() {
  local variant="$1" project="$2" package template_dependencies="" scopes='"com.cysharp", "jp.hadashikick"'
  if is_guide "$variant"; then
    cp -R "$WORK_DIR/template" "$project"
    template_dependencies="$(dependencies_in "$project/Packages/manifest.json")"
  fi

  mkdir -p "$project/Assets" "$project/Packages" "$project/ProjectSettings"
  cp "$CLIENT_DIR/ProjectSettings/ProjectVersion.txt" "$project/ProjectSettings/"

  if has_package "$variant" Language; then scopes="$scopes, \"org.nuget\""; fi
  {
    echo '{'
    echo '  "scopedRegistries": ['
    echo "    { \"name\": \"OpenUPM\", \"url\": \"https://package.openupm.com\", \"scopes\": [$scopes] }"
    echo '  ],'
    echo '  "dependencies": {'
    { manifest_dependencies "$variant"; echo "$template_dependencies" | grep . ; } | sort -u | sed 's/^\([^ ]*\) \(.*\)$/    "\1": "\2",/' | sed '$ s/,$//'
    echo '  }'
    echo '}'
  } > "$project/Packages/manifest.json"

  if [ "$variant" = assets ] && [ -n "${UNITYPACKAGE:-}" ]; then
    # On its own, because the scripts of the check do not compile before the packages are there.
    "$UNITY" -batchmode -nographics -quit --burst-disable-compilation -projectPath "$project" -importPackage "$UNITYPACKAGE" -logFile "$project-import.log" || return 1
  elif [ "$variant" = assets ]; then
    mkdir -p "$project/Assets/LighthouseExtends"
    for package in $(packages_of "$variant"); do
      cp -R "$(source_dir "$package")" "$project/Assets/$([ "$package" = Core ] || echo LighthouseExtends/)"
    done
  fi

  mkdir -p "$project/Assets/InstallCheck"
  cp -R "$TOOL_DIR/Project/Compile" "$project/Assets/InstallCheck/"
  if is_guide "$variant"; then
    cp -R "$TOOL_DIR/Project/Core" "$TOOL_DIR/Project/Guide" "$project/Assets/InstallCheck/"
    cp -R "$GUIDE_DIR" "$project/Guide"
    return
  fi

  if has_package "$variant" Core; then
    cp -R "$TOOL_DIR/Project/Core" "$project/Assets/InstallCheck/"
    cp -R "$TOOL_DIR/Project/Product" "$project/Assets/"
  fi
  if has_package "$variant" ScreenStack; then cp -R "$TOOL_DIR/Project/ScreenStack" "$project/Assets/InstallCheck/"; fi
}

run_unity() {
  local project="$1" method="$2" log="$3" start code
  shift 3
  start="$(date +%s)"
  # Burst would compile the code of the render pipeline, which says nothing about these packages.
  "$UNITY" -batchmode "$@" --burst-disable-compilation -projectPath "$project" -executeMethod "$method" -logFile "$log"
  code=$?
  echo "  $method: exit code $code, $(( $(date +%s) - start )) s, log: $log"
  if [ $code -ne 0 ]; then
    grep -hE 'error CS[0-9]+|\[InstallCheck\]|An error occurred while resolving packages|^  *(com|org|jp)\.[a-z.-]*:' "$log" | sort -u | head -30
  fi
  return $code
}

check_variant() {
  local variant="$1" project="$WORK_DIR/$1" generate="" verify=InstallCheck.CompileCheck.Verify
  if has_package "$variant" Core; then generate=InstallCheck.CoreCheck.Generate; verify=InstallCheck.CoreCheck.Verify; fi
  if has_package "$variant" ScreenStack; then generate=InstallCheck.ScreenStackCheck.Generate; fi

  create_project "$variant" "$project" || { echo "  The project could not be created."; return 1; }
  if is_guide "$variant"; then
    # Quits on its own, and needs a graphics device: buttons are clicked where they are drawn.
    run_unity "$project" InstallCheck.GuideCheck.Run "$project.log" || return 1
  else
    if [ -n "$generate" ]; then run_unity "$project" "$generate" "$project-generate.log" -nographics -quit || return 1; fi
    run_unity "$project" "$verify" "$project-verify.log" -nographics -quit || return 1
  fi

  # Installed packages are read-only and live in Library. Nothing may be written next to the manifest.
  if [ "$(ls "$project/Packages" | tr '\n' ' ')" != "manifest.json packages-lock.json " ]; then
    echo "  Unexpected files in Packages: $(ls "$project/Packages" | tr '\n' ' ')"
    return 1
  fi
}

# Internal: checks one variant and prints its result in one piece. The parent runs several of these at the same time.
if [ "${1:-}" = --one ]; then
  if output="$(check_variant "$2")"; then echo "PASSED $2"; code=0; else echo "FAILED $2"; code=1; fi
  echo "$output"
  exit $code
fi

if [ $# -eq 0 ]; then set -- $ALL_VARIANTS; fi
for variant in "$@"; do
  if ! packages_of "$variant" > /dev/null; then echo "Unknown variant: $variant (known: $ALL_VARIANTS)"; exit 2; fi
done

UNITY="${UNITY:-$("$TOOL_DIR/../find-unity.sh")}"
if [ -z "$UNITY" ]; then echo "Unity was not found. Set UNITY to the path of the executable."; exit 2; fi

TEMPLATE="${TEMPLATE:-$(find_template)}"

WORK_DIR="${WORK_DIR:-$(mktemp -d)}"
mkdir -p "$WORK_DIR/packages"
for variant in "$@"; do
  if [ -e "$WORK_DIR/$variant" ]; then echo "$WORK_DIR/$variant already exists. Use an empty WORK_DIR."; exit 2; fi
done
for package in $(packages_of all); do pack "$package"; done
for variant in "$@"; do
  if is_guide "$variant" && [ ! -e "$WORK_DIR/template" ]; then
    create_template_project || { echo "The template project could not be created. Log: $WORK_DIR/template.log"; exit 1; }
  fi
done

export UNITY WORK_DIR
printf '%s\n' "$@" | xargs -n 1 -P "${JOBS:-2}" "$TOOL_DIR/install-check.sh" --one
