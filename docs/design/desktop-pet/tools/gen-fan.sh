#!/bin/zsh
# gen-fan.sh <out-dir> <name> <fan> [<extra reference> ...]: a design sheet of one of the eight fans who come to her live
# stream (the 直播 daily, #429). Prompts: fan-<fan>-base.txt (the character), fan-sheet.txt (layout, style, the eight
# drawings; a fan's own fan-<fan>-sheet.txt instead, where its drawings differ) and fan-negative.txt; the sprite's sheet
# and the 捣蛋鬼's go along only as the rendering of this world to match.
set -e
T=${0:A:h}; M=${T:h:h}/mascot; G=${1:A}; out=$2; f=$3; shift 3
sheet=$T/fan-$f-sheet.txt; [[ -f $sheet ]] || sheet=$T/fan-sheet.txt
body="$(cat $T/fan-$f-base.txt) $(cat $sheet) $(cat $T/fan-negative.txt)"
refs=(-i $M/textures/sprite-sheet.webp -i ${T:h}/textures/prankster-pose-1.webp); for r in "$@"; do refs+=(-i ${r:A}); done
rm -f "${G:?}/${out:?}.png"  # the success check below must not pass on an old file
prompt="Use your built-in image generation tool (not code) to create ONE image, then copy the generated PNG file to $G/$out.png. Do not write any code. Image: $body"
print -r -- "$prompt" | $T/codex.sh -C $G $refs -o $G/$out.log.txt
[[ -f $G/$out.png ]] && echo "OK $out" || { echo "NO OUTPUT $out"; exit 1; }
