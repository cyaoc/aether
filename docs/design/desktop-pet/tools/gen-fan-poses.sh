#!/bin/zsh
# gen-fan-poses.sh <out-dir> <fan> [magenta]: the pose sheet of one of the fans at her live stream (#429), drawn from its
# approved design sheet textures/fan-<fan>-sheet.webp. Prompts: fan-poses.txt (layout, cells 1-3, the same for every fan),
# fan-<fan>-poses.txt (cells 4-6) and fan-negative.txt. The ground is #00FF00 green, or #FF00FF magenta for a fan that is
# green itself (the submarine): key it with fan-cells.py. Out: <out-dir>/fan-<fan>-poses.png.
set -e
T=${0:A:h}; M=${T:h:h}/mascot; G=${1:A}; f=$2; out=fan-$f-poses
bg="perfectly flat solid #00FF00 chroma-key green, with no green anywhere on the creature"
[[ $3 == magenta ]] && bg="perfectly flat solid #FF00FF magenta, with no magenta anywhere on the creature"
body="$(cat $T/fan-poses.txt) $(cat $T/fan-$f-poses.txt) BACKGROUND: $bg. $(cat $T/fan-negative.txt)"
rm -f "${G:?}/${out:?}.png"  # the success check below must not pass on an old file
prompt="Use your built-in image generation tool (not code) to create ONE image, then copy the generated PNG file to $G/$out.png. Do not write any code. Image: $body"
print -r -- "$prompt" | $T/codex.sh -C $G -i $M/textures/sprite-sheet.webp -i ${T:h}/textures/fan-$f-sheet.webp -o $G/$out.log.txt
[[ -f $G/$out.png ]] && echo "OK $out" || { echo "NO OUTPUT $out"; exit 1; }
