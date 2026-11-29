# Player Animation Detail Reference - 128 Poses and Clips

Use [64 Complete Sequences](PLAYER_ANIMATION_PROMPTS_GROUPED.md) for new animation generation. This older bank remains a detailed pose/cleanup reference, not a requirement to generate every small clip separately.

Every fenced prompt below is an English single paragraph of at most 1000 characters, including spaces and punctuation, without durations or timestamps. Copy only the fenced text; character counts and modes are outside the prompt. The accompanying TXT files contain the prompt body only. All left/right directions are from the character's perspective. Use the right hand for the sword, a left-hip scabbard and the left hand below the right for two-handed grips.

Generated motion is a proposal. The game supplies movement, collision, damage, chain attachment and blink visibility; check grips, contacts and transitions on the exported rig. Nothing in these documents changes gameplay code.
## Current skill mapping and priority

| Clip numbers | Purpose | Priority |
| --- | --- | --- |
| 001–020 | Skill 1: Void Rend — approach, draw launch, grounded overhead charge, aerial blink cuts, descent and sheathing | First |
| 021–025 | Skill 2: Cat Pounce Double Cut | First |
| 026–028 | Skill 3: Crescent Dash | First |
| 029–033 | Skill 4: Skyfall Cross | First |
| 034–045 | Chain targeting, self-pull, arrival Water-Surface Slash, target pull and release | First |
| 046–067 | Light/heavy attacks, combos, jump-slide cuts and counters | First / expansion |
| 068–083 | Rolls, evasions, jumping, falling and landings | First |
| 084–096 | Intentional ledge catches, cliff/rock mantles and wall climbing | First / expansion |
| 097–128 | Locomotion, guard, reactions, recovery, death and interactions | Expansion |


Suggested assembly: Skill 1 = 001 → 003 → 002 as needed → 004 → 005/006 → 007 → 008–016 selected per pass → 017/019 → 018 → 020. Sheathing may overlap the late descent through animation blending; avoid a second landing. Skill 2 = 021 → 022 → 023 → 024 → 025. Skill 3 = 026 → 027 → 028. Skill 4 = 029 → 030 → 031 → 032/033. Split-source clip lengths are not additive runtime requirements: trim and blend them to the existing timings.

## Skill 1 — Void Rend

### 001. Skill 1 — Left-Hip Draw Preparation

Characters: **445 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter snaps from combat guard into a low draw-ready posture. Bend both knees, lower the hips, lean the torso forward about thirty degrees and keep the head looking toward the target. Reach the right hand across the abdomen to the sword handle at the left hip; the left hand braces the scabbard. Make one compact weight shift without drawing yet. Finish holding this tense crouched pose. No overhead windup or extra attack.
```

### 002. Skill 1 — Low Draw-Dash Loop

Characters: **461 / 1000**. Mode: in-place locomotion loop.

```text
A right-handed fighter performs a very fast low sprint cycle while preparing a sword draw. Keep the right hand gripping the sheathed sword at the left hip and the left hand stabilizing the scabbard; neither arm pumps. Lean the torso forward with a stable spine and focused head. Alternate a sharply driving knee with a long trailing leg, using quick springy foot contacts. Maintain the same heading and a continuous cyclic rhythm. Do not draw the sword or jump.
```

### 003. Skill 1 — Explosive Dash Start

Characters: **456 / 1000**. Mode: one-shot, in place.

```text
Starting in a crouched sword-draw stance with the right hand at the left hip, push explosively from the rear foot. Drive the leading knee forward, extend the trailing leg and pitch the whole body into a low acceleration posture. Keep both hands at the left-hip sword and scabbard rather than pumping the arms. Show powerful ankle, knee and hip extension. Finish in the first contact pose of a fast low sprint, ready to continue running. No sword swing yet.
```

### 004. Skill 1 — Arrival Draw and Upward Launcher

Characters: **497 / 1000**. Mode: one-shot, in place.

```text
From a low forward draw-dash posture, plant the leading foot and explosively straighten through the legs and hips. Draw the sword from the left hip with the right hand and cut upward through the space directly ahead, finishing above shoulder height. The left hand releases the scabbard and balances near the ribs. Use one uninterrupted accelerating arc from the hip to high guard, with clear torso extension. End standing firmly on the ground. No preliminary overhead swing and no backward recoil.
```

### 005. Skill 1 — Enter Overhead Charging Flourish

Characters: **476 / 1000**. Mode: one-shot, in place.

```text
After an upward sword draw, settle into a wide planted stance and bring the right sword hand above the crown. Begin a controlled circular sword flourish above the head with a naturally flexed elbow. Keep the left hand near chest height as a balancing counterweight. The torso remains upright and the feet remain planted. Finish entering a smooth overhead circle, ready for a charging loop. The body must not spin, orbit or jump; the circular movement belongs to the sword arm.
```

### 006. Skill 1 — Grounded Overhead Charge

Characters: **516 / 1000**. Mode: planted charge.

```text
A sword fighter stands grounded with feet wider than the hips and performs a sustained overhead sword flourish. The right hand guides broad circular paths above the head with coordinated shoulder, elbow and wrist motion; the left hand remains near the chest for balance. Build tension through the back and legs while keeping the face aimed forward. Make about three controlled circles, increasing intent without losing grip. Keep the feet planted and the torso steady. No whole-body spinning, levitation or marching.
```

### 007. Skill 1 — Charged Release

Characters: **494 / 1000**. Mode: one-shot, in place.

```text
From a planted overhead sword charge, stop the circular flourish by gathering the blade into a compact high guard. Brace through the rear leg, rotate the hips and snap a powerful descending diagonal cut through the space ahead. The shoulders follow the hips, then the arms release last. Finish with the blade extended diagonally across the front and the knees loaded for an immediate launch. Give the strike a short violent acceleration and controlled follow-through. Do not add a second swing.
```

### 008. Skill 1 — Aerial Blink Departure

Characters: **482 / 1000**. Mode: air pose, one-shot.

```text
A sword fighter already suspended in midair compresses into a blink-departure pose. Pull one knee toward the abdomen, stretch the opposite leg backward, turn the hips slightly and draw the sword close beside the ribs. Keep the chin aligned with the next travel direction and the free hand close to the torso. Make the compression sharp and purposeful, then hold the loaded pose briefly. Animate the body only, without ground contact, a takeoff, a landing or an actual disappearance.
```

### 009. Skill 1 — High-Speed Aerial Travel Pose

Characters: **475 / 1000**. Mode: air pose loop.

```text
A sword fighter holds a streamlined high-speed airborne dash posture. Pitch the torso forward, lead with the head and one shoulder, fold the front knee and extend the other leg behind. Keep the sword close along the side, angled clear of both legs, and the free hand tucked near the chest. Add restrained tension changes in the hips and shoulders to suggest extreme acceleration. Maintain the same facing without running steps, winglike arm movements, a takeoff or a landing.
```

### 010. Skill 1 — Aerial Right-to-Left Blink Cut

Characters: **500 / 1000**. Mode: air pose, one-shot.

```text
Already airborne, a right-handed sword fighter coils the torso with the sword beside the right shoulder, then snaps one fast horizontal cut from the character's right to left across chest height. Lead with the hips and let the shoulders and blade follow in quick succession. Scissor the legs to counterbalance without touching the ground. Finish with the right hand across the left side and the body compressed for another aerial redirection. One clean cut, no spin, no landing and no extra flourish.
```

### 011. Skill 1 — Aerial Left-to-Right Blink Cut

Characters: **492 / 1000**. Mode: air pose, one-shot.

```text
Already airborne with the sword gathered across the left side, a right-handed fighter reverses the hips and whips one horizontal returning cut from the character's left to right. Keep the right-hand grip closed and the cutting path level across the front of the torso. Counterbalance with a compact free arm and alternating bent legs. Finish with the sword outside the right shoulder, ready to redirect immediately. Show a quick accelerating strike, not a slow floating arm sweep. No landing.
```

### 012. Skill 1 — Rising Diagonal Blink Cut

Characters: **463 / 1000**. Mode: air pose, one-shot.

```text
A sword fighter already in midair starts with the right hand near the left hip and the knees tucked. Uncoil the torso into one rising diagonal sword cut from low left to high right. Extend the leading leg slightly while the other remains folded to create a strong ascending silhouette. Keep the wrist aligned with the handle and the blade clear of the head. Finish in a compact high guard. Animate body mechanics only; do not add root ascent, a jump or a landing.
```

### 013. Skill 1 — Descending Diagonal Blink Cut

Characters: **503 / 1000**. Mode: air pose, one-shot.

```text
From an airborne high guard beside the right shoulder, deliver one snapping diagonal cut down toward the character's left side. Contract the abdomen and rotate the hips before the shoulder and right arm accelerate. Keep both legs off the ground, one folded and one trailing to balance the downward intention. End with the sword low and forward, with enough elbow bend to redirect. No ground slam, full-body somersault or landing. The strike should read as a precise fast pass through a suspended target.
```

### 014. Skill 1 — Midair Redirection to the Left

Characters: **485 / 1000**. Mode: air pose transition.

```text
A sword fighter floating in a forward dash pose sharply redirects attention and body orientation to the character's left. The eyes and head turn first, followed by the shoulders and hips. Tuck the legs to reduce rotational inertia, keep the sword gathered close to the body and extend the free forearm slightly for balance. Finish in a left-facing loaded dash posture without completing a full spin. No foot contact or root travel; this is a short airborne direction-change transition.
```

### 015. Skill 1 — Midair Redirection to the Right

Characters: **477 / 1000**. Mode: air pose transition.

```text
A sword fighter already airborne snaps into a new travel direction to the character's right. Turn the head first, then bring the chest and pelvis into alignment while folding the knees. Keep the right sword hand near the ribs and the blade clear of the body. Let the free arm provide a small counter-rotation. Finish in a compact right-facing attack-ready flight pose. Avoid a full spin, running steps, a takeoff or a landing. The transition must look deliberate and immediate.
```

### 016. Skill 1 — Final Aerial Cross-Body Cut

Characters: **516 / 1000**. Mode: air pose, one-shot.

```text
Already airborne, gather the sword above the right shoulder with the left hand joining below the right on the handle. Coil briefly through the waist, then release one decisive two-handed diagonal cut across the front from high right to low left. Extend the legs into a controlled descending silhouette after the strike. Finish with the sword forward and low, shoulders settling and eyes fixed ahead, ready to begin recovery. Use a larger follow-through than the preceding rapid cuts, without a somersault or landing.
```

### 017. Skill 1 — Controlled Recovery Descent

Characters: **502 / 1000**. Mode: air pose, engine-driven descent.

```text
After a final airborne sword cut, a fighter smoothly regains an upright orientation for a controlled descent. Lower the shoulders, bring the sword safely beside the right hip and let the legs lengthen below the pelvis. During the final part, bend the knees and position one foot slightly ahead for a single landing. Maintain calm focus and restrained momentum. Begin already airborne and end just before ground contact. Do not add a second jump, a midair walk or an automatic return to a standing idle.
```

### 018. Skill 1 — Single Finisher Landing

Characters: **455 / 1000**. Mode: landing contact.

```text
A sword fighter lands once from a controlled descent. The leading foot contacts first, the second foot settles a fraction later, and the hips drop into a firm low stance as the knees absorb the impact. Keep the upper body stable and the sword hand safely beside the hip, compatible with a weapon already being sheathed. Rise only slightly into a poised finish. No bounce, second landing, added cut or theatrical kneel. End ready for a calm finishing hold.
```

### 019. Skill 1 — Deliberate Finishing Sheathe

Characters: **518 / 1000**. Mode: upper-body-focused one-shot.

```text
A right-handed sword fighter deliberately returns the blade to a scabbard at the left hip. The left hand steadies the scabbard mouth; the right hand brings the blade into alignment in front of the body, then guides it along one clear insertion axis. Keep the shoulders relaxed and the head facing ahead. Finish with a small decisive closing motion and the right hand resting on the handle. Avoid wrist contortion or passing the blade through the abdomen. Keep the lower body quiet for blending with descent or landing.
```

### 020. Skill 1 — Calm Final-Break Hold

Characters: **471 / 1000**. Mode: planted finishing hold.

```text
A sword fighter stands calmly after sheathing the weapon at the left hip. Keep the right hand resting on the handle and the left hand relaxed near the scabbard, feet planted in a balanced stance. Show a small settling breath and a restrained shift through the shoulders while looking forward with composure. The body does not react to an imagined explosion behind it. Maintain the same position and orientation. No additional attack, bow, turn or second sheathing action.
```

## Skill 2 — Cat Pounce Double Cut

### 021. Skill 2 — Pounce Compression

Characters: **449 / 1000**. Mode: one-shot, in place.

```text
A nimble sword fighter compresses into a compact pounce preparation. Lower the hips, load both bent legs and lean toward the target while keeping the sword close to the right side. Lift the heels slightly as tension gathers through the ankles. Keep the free left hand forward for balance and the head level. Finish at the exact moment before pushing off. This is one sharp preparation without an actual jump, an attack or a prolonged crouching idle.
```

### 022. Skill 2 — Forward Pounce Flight

Characters: **461 / 1000**. Mode: air pose, engine-driven arc.

```text
A sword fighter travels through a short forward pounce, already leaving the ground at the opening pose. Drive the front knee upward, trail the other leg and bring the sword from the right hip into a compact attacking guard. Keep the torso aimed at the target throughout the arc. Near the end, gather the legs beneath the hips and coil the shoulders for an immediate double cut. No extra flip or running cycle. End poised to attack rather than returning to idle.
```

### 023. Skill 2 — Fast Alternating Double Cut

Characters: **484 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter delivers exactly two connected cuts after a pounce. First snap a descending diagonal strike from high right to low left, then reverse the hip rotation into a rising return from low left to high right. Keep the knees springy and the free hand close to the chest. Each cut has a brief acceleration and readable follow-through, with no idle pause between them. Finish balanced with the sword high enough to cover a retreat. No third strike or full-body spin.
```

### 024. Skill 2 — Backward Return Hop

Characters: **470 / 1000**. Mode: engine-driven backward hop.

```text
After a double sword cut, push sharply away into a backward retreating hop while keeping the chest and gaze toward the opponent. Tuck the knees briefly, hold the sword diagonally across the front as protection and use the free left arm to stabilize. Extend the feet beneath the body near the end, ready to land behind the starting attack position. The retreat should feel elastic and intentional. No backward somersault, extra sword swing or turn away from the opponent.
```

### 025. Skill 2 — Return-Hop Landing

Characters: **463 / 1000**. Mode: landing contact.

```text
A sword fighter finishes a backward hop while still facing the opponent. Land on the rear foot and then the front foot in quick succession, bending the knees to absorb backward momentum. Keep the sword across the torso until balance is recovered, then settle into a low ready guard. The chest must not tip backward uncontrollably. One landing only, without bouncing, kneeling or adding an attack. Finish with both feet grounded and ready to move in any direction.
```

## Skill 3 — Crescent Dash

### 026. Skill 3 — Crescent-Dash Launch

Characters: **444 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter shifts into a low explosive forward dash. Pull the sword across to the left side of the waist, coil the torso and drive off the rear foot. Keep the shoulders below normal running height and the free hand close to the ribs. Finish with the hips committed forward and the sword still loaded for a left-to-right horizontal sweep. The preparation is compact, with no jump or overhead windup. Do not perform the cut yet.
```

### 027. Skill 3 — Crescent Pass-Through Cut

Characters: **490 / 1000**. Mode: in-place strike, engine drives dash travel.

```text
In a low forward dash posture, a right-handed sword fighter performs one sweeping cut from the character's left to right at waist height. Lead with hip rotation, accelerate the blade across a broad horizontal arc and keep the torso leaning slightly into the travel direction. The leading leg reaches for a stabilizing contact while the rear leg trails. Finish beyond the imagined target with the sword extended to the right. One decisive pass-through strike, no spin, second hit or retreat.
```

### 028. Skill 3 — Dash Brake and Recovery

Characters: **464 / 1000**. Mode: braking contact, in place.

```text
Immediately after a left-to-right dashing sword cut, plant the forward foot to brake. Let the hips sink, the trailing foot catch up and the shoulders finish rotating without overbalancing. Keep the sword outside the right side, then gather it into a ready guard. Show a short controlled skid posture through the bent knee rather than more running steps. Remain facing the dash direction and finish balanced. No backward teleport, jump, sheathing or additional cut.
```

## Skill 4 — Skyfall Cross

### 029. Skill 4 — Rising Attack Launch

Characters: **457 / 1000**. Mode: rising body pose, engine drives ascent.

```text
A sword fighter launches upward toward a point above the opponent. Extend the legs forcefully, then gather one knee as the chest rises and the sword comes into a high diagonal guard beside the right shoulder. The left hand approaches the handle for control. Keep the head tracking a target below and ahead. Finish already airborne with the body compact and prepared for crossed cuts. Do not include an initial running approach, a spinning flip or a landing.
```

### 030. Skill 4 — Apex Cross-Cut Preparation

Characters: **465 / 1000**. Mode: air pose.

```text
Already airborne above an opponent, a sword fighter gathers into a brief apex preparation. Draw the sword toward the right shoulder, angle the chest slightly downward and bend both knees beneath the hips. Keep the left hand ready to support the handle without obscuring the face. Make a small deliberate torso coil for two crossing diagonal strikes. End loaded to cut, with no ground contact or extra jump. This is a short transition, not a prolonged floating pose.
```

### 031. Skill 4 — Airborne X Double Cut

Characters: **475 / 1000**. Mode: air pose, one-shot.

```text
A sword fighter already suspended above the opponent performs exactly two extremely fast diagonal cuts forming an X in the space ahead. Cut from high right to low left, then immediately reverse from high left to low right with a compact re-chamber. Rotate the hips to support both directions while the tucked legs counterbalance. Keep the right hand on the handle throughout. Finish with the blade low and the body ready to descend. No third swing, full-body spin or landing.
```

### 032. Skill 4 — Controlled Downward Recovery

Characters: **471 / 1000**. Mode: air pose.

```text
Following an airborne X-shaped double cut, a sword fighter reorients upright for a short downward recovery. Gather the sword safely alongside the torso, lower both legs and prepare the feet beneath the hips. Keep the gaze forward while bending the knees in anticipation of contact. Begin in midair and stop just before landing. No additional attack, somersault or separate jump. Use a concise motion suitable for blending into a landing rather than a long cinematic fall.
```

### 033. Skill 4 — Cross-Cut Landing

Characters: **442 / 1000**. Mode: landing contact.

```text
A sword fighter lands after an aerial double cut. Contact the ground with both feet slightly staggered, compress through the knees and hips, then rise into combat guard. Keep the sword low and away from the legs, bringing it back to a safe ready position only after the impact is absorbed. Show one compact landing without a bounce, second strike or kneeling flourish. End balanced and immediately able to move. The opponent remains in front.
```

The current Skill 4 prototype returns to its origin immediately after the cross-cut. Clips 032–033 propose a visible return; using them would need an agreed choreography/timing change rather than silently changing teammate gameplay.

## Chain Skill — Pull, Arrival Slash and Release

### 034. Chain — Targeting Hold

Characters: **462 / 1000**. Mode: in place.

```text
A right-handed sword fighter aims a chain-launching left hand at a target ahead. Extend the left forearm with a soft elbow, keep the right sword hand near the right hip and shift the weight into a stable staggered stance. Track the aim direction with the head and upper chest while keeping the lower body quiet. Maintain a tense but reusable aiming hold with subtle breathing. No chain object needs to appear, and no pulling, throwing or sword attack occurs yet.
```

### 035. Chain — Launch Gesture

Characters: **442 / 1000**. Mode: one-shot, in place.

```text
From a combat stance, snap the left forearm toward a target as if launching a wrist-mounted chain. The shoulder and elbow extend in quick succession while the torso turns slightly behind the gesture. Keep the right-hand sword low and clear of the left arm. Finish with the left arm extended and the knees braced, ready to receive tension. One concise release gesture, not a thrown punch sequence. Do not generate a chain, projectile or enemy.
```

### 036. Chain — Tension Catch

Characters: **450 / 1000**. Mode: one-shot, in place.

```text
A sword fighter suddenly feels a chain become taut through the extended left arm. Let the left shoulder pull forward first, then resist through the back and bent knees. Keep the left elbow slightly flexed to avoid locking the joint, and gather the right sword hand close to the waist. The body leans toward the anchor without stepping yet. Finish in a loaded tug posture, clearly ready to be pulled forward. No uncontrolled flailing or backward fall.
```

### 037. Chain — Grounded Self-Pull Start

Characters: **462 / 1000**. Mode: one-shot, engine drives pull.

```text
A chain pulls a sword fighter forward through the left arm. Lean the torso toward the anchor, push lightly from the rear foot and let both feet leave the ground as the hips follow the taut arm. Keep the sword in the right hand trailing safely outside the body. Gather the knees into a compact airborne posture rather than starting a running cycle. Finish with the left shoulder leading and the gaze fixed on the anchor. No independent chain geometry is required.
```

### 038. Chain — Airborne Self-Pull Travel

Characters: **478 / 1000**. Mode: air pose.

```text
A sword fighter is pulled rapidly through the air by the extended left arm toward an anchor ahead. Let the chest and left shoulder lead while the hips and legs trail slightly behind. Keep the knees bent enough to control the silhouette and hold the right-hand sword back along the outside of the right leg. Add small tension adjustments in the shoulders and abdomen. Maintain forward attention without running in midair, spinning, landing or making a sword attack during travel.
```

### 039. Chain — Arrival Brake into Left-Side Sword Chamber

Characters: **468 / 1000**. Mode: transition, contact or air pose variant.

```text
As a forward chain pull ends, a sword fighter draws the knees beneath the hips and folds the left arm inward to release tension. Simultaneously gather the right sword hand across to the character's left side at waist height, keeping the blade clear of the torso. Coil the hips and settle the chest toward the target. Finish loaded for an immediate left-to-right level cut. Do not swing yet, turn away or add a separate jump. The braking motion is short and controlled.
```

### 040. Chain — Water-Surface Slash, Left to Right

Characters: **529 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter begins with the sword chambered across the left side at waist height. Drive the hips first and snap one extremely fast horizontal cut from the character's LEFT to RIGHT through the space directly ahead. Keep the blade path level, parallel to a calm water surface, without an upward or downward diagonal. The shoulders follow the waist and the free left hand retracts safely. Finish with the sword outside the right side and the knees balanced. One clean cut with a short controlled recovery, no spin.
```

### 041. Chain — Full Pull-to-Water-Surface-Slash Reference

Characters: **483 / 1000**. Mode: combined reference; split for gameplay.

```text
A sword fighter aims the left hand forward, catches tension and is pulled into a short airborne approach. Keep the sword in the right hand. Near arrival, fold the knees beneath the hips, release the left arm and gather the sword across the left waist. Immediately rotate the hips into one very fast level cut from the character's left to right, then settle into guard. Make the pull, chamber and strike flow continuously without an idle stop. No extra strike, spin or diagonal slash.
```

### 042. Chain — Pull an Enemy Toward the Player

Characters: **459 / 1000**. Mode: planted pull.

```text
A sword fighter braces in a staggered stance and hauls a heavy target closer with the left arm. Reach forward first, grip as if holding a taut chain, then drive the left elbow back toward the ribs while shifting weight into the rear leg. Keep the right-hand sword low and ready. Show resistance through the back and hips rather than a loose arm wave. Finish balanced and prepared to attack a target arriving directly ahead. No enemy or chain mesh is required.
```

### 043. Chain — Directional Target Fling

Characters: **476 / 1000**. Mode: one-shot, in place.

```text
A sword fighter redirects tension through the left arm and flings an attached target toward the character's left. Load the hips to the right, then pivot through the feet and pull the left shoulder and arm across in a powerful sweeping release. Keep the right sword hand protected near the hip. Finish with a grounded counterbalanced stance and the left arm extended toward the release direction. Animate the pulling gesture only, not a full body spin or a visible enemy throw.
```

### 044. Chain — Release and Retract

Characters: **421 / 1000**. Mode: one-shot, in place.

```text
A sword fighter releases tension from the extended left arm and retracts the forearm smoothly toward the chest, as if recalling a wrist-mounted chain. Let the shoulders relax and the hips recenter over both feet. Keep the right sword hand at a safe low guard and the gaze on the target. Finish in the same ready stance used before aiming. One economical recovery gesture without a second launch, flourish, jump or attack.
```

### 045. Chain — Failed Anchor Recovery

Characters: **422 / 1000**. Mode: one-shot, in place.

```text
A sword fighter expects a chain to catch but the tension suddenly disappears. Let the extended left arm overshoot slightly, take a small stabilizing weight shift through the knees and retract the hand to guard. Keep the sword in the right hand clear of both legs. Show a brief controlled loss of resistance, not a dramatic fall or stun. Finish alert and ready to move, with no repeated casting gesture or automatic attack.
```

## Attacks and Combo Extensions

### 046. Light Combo 1 — Descending Forehand

Characters: **428 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter delivers a quick opening diagonal cut from high right to low left. Make a small rear-leg push and hip turn, followed by the shoulder and a compact accelerating sword stroke. Keep the free hand near the chest and the feet in a balanced stagger. Finish with the sword low on the left, deliberately ready for a returning cut. Do not reset fully to idle, add a second hit or turn the back to the target.
```

### 047. Light Combo 2 — Returning Cut

Characters: **466 / 1000**. Mode: one-shot, in place.

```text
Starting with the sword low on the character's left after a forehand strike, reverse the hips and deliver one fast returning cut toward the right. Bring the blade through a slightly rising path, keeping the right-hand grip firm and the elbow naturally bent. Transfer weight between the feet without crossing the legs. End with the sword raised beside the right shoulder, ready for a stronger finishing strike. No idle pause, third cut or exaggerated spinning motion.
```

### 048. Light Combo 3 — Committed Finisher

Characters: **478 / 1000**. Mode: one-shot, in place.

```text
From a high right-side guard, a sword fighter joins the left hand below the right on the handle and delivers one committed downward diagonal finisher. Drive through the hips and front knee, accelerate the blade late and allow a firm low follow-through. The chest follows the cut without collapsing forward. Recover into a balanced guard after a short settling beat. Make this heavier than a light opener while remaining responsive. No additional swing or prolonged victory pose.
```

### 049. Complete Three-Hit Sword Combo

Characters: **506 / 1000**. Mode: combined reference; split at transitions.

```text
A right-handed sword fighter performs exactly three connected attacks: a quick descending right-to-left cut, a returning left-to-right cut and a heavier downward diagonal finisher. Each strike flows from the previous follow-through through coordinated hip rotation and weight transfer. The final hit uses both hands on the same handle and a stronger leg drive. Keep the torso facing the opponent and avoid full spins. End in combat guard. Distinguish short fast cuts from the more committed final recovery.
```

### 050. Quick Vertical Chop

Characters: **425 / 1000**. Mode: one-shot, in place.

```text
A sword fighter makes one compact vertical chop from above the forehead to the space directly ahead. Lift the right elbow only as much as needed, then snap the blade downward with a short hip drop and shoulder drive. Keep the free left hand tucked safely near the chest. The cut is fast and direct, with a brief controlled stop at low guard. No slow overhead preparation, second hit, broad horizontal sweep or full-body jump.
```

### 051. Quick Horizontal Slash

Characters: **442 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter delivers one rapid horizontal slash from the right side across to the left at chest height. Use a small hip snap and compact shoulder rotation, with the blade accelerating through the center of the arc. Keep the feet balanced and the left hand clear of the cutting path. Finish with a short controlled recovery into guard. The action should feel precise and immediate, with no long windup, extra cut or body spin.
```

### 052. Forward Sword Thrust

Characters: **440 / 1000**. Mode: one-shot, in place.

```text
A right-handed fighter chambers the sword close to the ribs, then extends one sharp forward thrust at chest height. Drive through the rear leg and hips while keeping the wrist aligned with the blade. The left hand counterbalances behind the guard without crossing the weapon. Recover by drawing the elbow back along the same line and regaining a stable stance. One thrust only, no sweeping cut, exaggerated lunge distance or added flourish.
```

### 053. Heavy Overhead Cleave — Full Action

Characters: **500 / 1000**. Mode: one-shot, in place.

```text
A sword fighter performs one powerful two-handed overhead cleave. Place the left hand below the right on the handle, widen the stance and sink the hips before lifting the sword behind and above the head. Drive upward from the rear leg, rotate the hips and violently pull the blade down through the centerline. Let the front knee absorb the commitment and the torso follow the blade. Finish in a deep stable follow-through, then recover. Show weight through the entire body, not a slow arm-only swing.
```

### 054. Heavy Cleave — Charge Entry

Characters: **419 / 1000**. Mode: one-shot, in place.

```text
A sword fighter brings both hands onto one handle, left hand below right, and loads a heavy overhead attack. Lower the center of mass, widen the stance and lift the blade behind the head with elbows bent. Shift weight into the rear leg and tighten the upper back while looking at the target. Finish in a stable high charged pose with visible tension. Do not release the strike, step forward or begin a looping flourish.
```

### 055. Heavy Cleave — Charged Hold

Characters: **444 / 1000**. Mode: planted charge loop.

```text
A sword fighter holds a fully charged two-handed overhead guard. Keep the left hand below the right on the same handle, elbows naturally bent and blade angled behind the head. Maintain bent knees and loaded rear-leg support with subtle breathing and controlled muscular tension. The hands and feet remain stable enough for a reusable hold. No attack release, repeated windup, bouncing or weapon spinning. Start and end in matching charge poses.
```

### 056. Heavy Cleave — Explosive Release

Characters: **451 / 1000**. Mode: one-shot, in place.

```text
Begin already in a loaded two-handed overhead sword pose. Drive through the legs and hips, then snap the torso and both arms into one forceful downward cleave. Keep both hands fixed on the same handle with the left below the right. The blade accelerates sharply through the front of the body and finishes low, while the front knee and hips absorb the momentum. Allow a brief heavy recovery before guard. No repeated preparation, second strike or jump.
```

### 057. Jump into Lateral Sliding Slash — Full Combo

Characters: **484 / 1000**. Mode: combined contact reference.

```text
A sword fighter makes a short forward combat jump, gathers the knees and lands into a low slide toward the character's left while still facing the opponent. Use the landing compression to coil the hips, then deliver one fast horizontal sword cut from left to right during the slide. Keep the sword clear of the knees and the free hand near the chest. Finish by planting a foot and rising into guard. One continuous jump, landing, lateral slide and cut; no extra flip or second attack.
```

### 058. Left Sliding Slash

Characters: **448 / 1000**. Mode: engine-driven lateral travel.

```text
A sword fighter drops low and slides toward the character's left while keeping the chest turned toward the opponent. Fold the right knee beneath the hips, extend the left leg slightly toward the slide and chamber the sword on the left. Snap one level left-to-right cut as the hips rotate, then plant the left foot to recover. Maintain a low balanced silhouette without collapsing onto the back. No somersault, second strike or backward-facing spin.
```

### 059. Right Sliding Slash

Characters: **462 / 1000**. Mode: engine-driven lateral travel.

```text
A sword fighter lowers the hips and slides toward the character's right while maintaining attention on the opponent. Keep the right-hand sword chambered safely outside the right shoulder and make one quick right-to-left horizontal cut during the slide. Use the free left arm to balance and keep the blade above both knees. Finish by planting the right foot and rising into guard. The right-handed weapon grip must not swap hands. No full-body spin or second cut.
```

### 060. Forward Slide Kick

Characters: **431 / 1000**. Mode: engine-driven forward slide.

```text
From a fast forward approach, a sword fighter drops into a controlled slide kick. Extend the left leg forward with the heel leading, fold the right leg beneath the body and lean the torso back just enough for balance. Hold the sword in the right hand high and outside the legs, never dragging it through the ground. After the slide, pull the extended foot inward and rise into a low guard. No sword strike or repeated sliding loop.
```

### 061. Running Slash

Characters: **451 / 1000**. Mode: in-place attack locomotion.

```text
A sword fighter transitions from a forward run into one forceful passing slash. Plant a strong leading step, turn the hips and cut diagonally from high right to low left without stopping the forward intent. The free arm counterbalances and the rear foot follows through naturally. Finish in a forward-ready stance that can continue into running or guard. Keep the sword in the right hand throughout. No stationary pause, full spin or extra combo hits.
```

### 062. Roll-to-Rising-Cut Counter

Characters: **438 / 1000**. Mode: combined contact reference.

```text
A sword fighter completes one compact forward shoulder roll and uses the recovery crouch to launch a rising sword cut from low left to high right. Keep the right-hand sword outside the rolling body and clear of the ground, with the left forearm supporting balance during recovery. Drive the cut through the hips as the legs straighten. End in a ready high guard. One roll and one cut only; no acrobatic flip or additional finishing swing.
```

### 063. Backstep-to-Thrust Counter

Characters: **426 / 1000**. Mode: engine-driven short retreat/return.

```text
A sword fighter makes one short backward evasive step while keeping the chest toward the opponent. Compress into the rear leg, chamber the right-hand sword near the ribs and immediately spring into one precise forward thrust. Keep the left hand clear and the head steady. Recover along the same line into guard. The retreat and counterattack should connect without an idle pause. No backward turn, long leap or sweeping slash.
```

### 064. Airborne Light Cut

Characters: **429 / 1000**. Mode: air pose, one-shot.

```text
A sword fighter already airborne performs one quick compact horizontal cut from right to left. Rotate the shoulders and hips together while scissoring the legs slightly for balance. Keep the free left hand near the chest and the right wrist aligned with the handle. Finish with the sword across the left side, still in midair and ready to fall or chain another action. No takeoff, landing, full spin or extended slow-motion pose.
```

### 065. Airborne Heavy Plunging Attack

Characters: **485 / 1000**. Mode: air-to-ground contact, engine drives descent.

```text
A sword fighter already airborne gathers both hands onto the handle, left below right, and raises the blade above the head. Fold the knees briefly, then extend into a forceful downward cleave as the body descends. Land in a deep staggered stance, keeping the blade ahead of the feet and absorbing the impact through the hips. Finish with a heavy controlled recovery. No additional takeoff, repeated slam or automatic bounce. The descending strike and landing form one committed action.
```

### 066. Single Turning Sweep

Characters: **469 / 1000**. Mode: one-shot; authored body yaw.

```text
A sword fighter performs one broad turning sweep using a right-handed blade. Load the hips, pivot through the feet and carry the sword through a wide horizontal arc while turning once around the vertical axis. Keep the blade outside the torso and the free left arm tucked for balance. Decelerate through a planted step and finish facing the original opponent. The turn has one clear attack and recovery, without continuous spinning, jumping or swapping the weapon hand.
```

### 067. Guard-to-Heavy Counter

Characters: **438 / 1000**. Mode: one-shot, in place.

```text
A sword fighter begins behind a compact two-handed sword guard. Absorb a short imagined impact through bent elbows and knees, then push the guard outward and rotate into one strong descending countercut. Keep the left hand below the right on the handle and drive the release through the hips. Finish low and balanced before regaining guard. The recoil and counterattack are connected, with no idle pause, shield appearing or extra strike.
```

## Evasion, Jumping and Landing

### 068. Forward Combat Roll

Characters: **460 / 1000**. Mode: contact motion; engine drives distance.

```text
A sword fighter performs one compact forward diagonal shoulder roll. Lower the hips, tuck the chin and roll across the shoulder and upper back without loading the neck. Keep the right-hand sword extended safely outside the rolling path and use the free left arm for balance. Bring the feet underneath the body and rise into a low combat guard. One continuous roll with a quick recovery, no airborne somersault, repeated roll or weapon passing through the body.
```

### 069. Backward Combat Roll

Characters: **441 / 1000**. Mode: contact motion; engine drives distance.

```text
A sword fighter drops the hips backward and performs one controlled backward shoulder roll. Tuck the head safely, keep the sword in the right hand outside the body and let the free arm guide the recovery. Bring the feet beneath the hips and rise while returning attention toward the original opponent. Show a compact evasive retreat rather than a large gymnast's flip. Finish in low guard without a second roll or an automatic counterattack.
```

### 070. Left Combat Roll

Characters: **425 / 1000**. Mode: contact motion; engine drives left travel.

```text
A right-handed sword fighter evades toward the character's left with one low diagonal shoulder roll. Drop the center of mass, tuck the body and pass smoothly over the left shoulder and upper back while keeping the blade outside the rolling silhouette. Recover onto both feet and reorient the chest toward the original opponent. Keep the weapon in the right hand. No cartwheel, high sideways flip, second roll or added attack.
```

### 071. Right Combat Roll

Characters: **424 / 1000**. Mode: contact motion; engine drives right travel.

```text
A sword fighter evades toward the character's right with one compact diagonal shoulder roll. Keep the right-hand sword extended safely outside the shoulder contact path so the blade does not pass beneath the body. Tuck the chin, rotate over the upper back and gather the feet for a quick low recovery. Finish facing the original opponent with both hands ready. No cartwheel, airborne flip, weapon-hand swap or repeated roll.
```

### 072. Quick Left Sidestep

Characters: **420 / 1000**. Mode: engine-driven lateral step.

```text
A sword fighter makes one explosive sidestep to the character's left without turning away from the opponent. Push from the right foot, keep the hips low and let the left foot catch the weight before the right foot follows. Maintain a compact right-handed sword guard and a steady head. Finish balanced and ready to counter. No foot crossing, rolling, jumping or sword attack. The movement is short, sharp and economical.
```

### 073. Quick Right Sidestep

Characters: **388 / 1000**. Mode: engine-driven lateral step.

```text
A sword fighter makes one sharp sidestep to the character's right while keeping the chest aimed at the opponent. Drive from the left foot, lower the hips and catch the weight on the right foot before the other foot follows. Keep the right-hand sword near guard and the free hand protected. Finish in a stable stance without crossing the legs. No roll, extra hop, spin or automatic attack.
```

### 074. Short Backstep

Characters: **406 / 1000**. Mode: engine-driven backward step.

```text
A sword fighter makes one short evasive backstep while staying square to the opponent. Push away from the front foot, let the rear foot catch the weight and settle the hips between both feet. Keep the sword near the right side and the left forearm protecting the chest. The head remains focused forward throughout. End ready to counter or move again. No backward turn, long jump, roll or additional attack.
```

### 075. Fast Sprint Jump — Full Reference

Characters: **458 / 1000**. Mode: contact/air reference.

```text
A sword fighter transitions from fast running into a powerful forward jump. Plant one foot sharply, drive the opposite knee and extend the takeoff leg through the ankle. In flight, pitch the torso forward with one knee leading and the other leg trailing to preserve momentum. Hold the right-hand sword alongside the body, clear of the legs. Prepare a staggered landing without slowing into a floating pose. One athletic jump, no somersault or midair running.
```

### 076. Standing Combat Jump

Characters: **424 / 1000**. Mode: contact/air reference.

```text
A sword fighter jumps vertically from a ready stance. Make a concise knee bend, extend through both feet and gather the knees slightly during the rise while keeping the sword safely beside the right hip. Maintain a stable chest and forward gaze. Extend the feet beneath the body during descent and absorb one landing through bent knees. The jump is responsive and athletic, without a long crouch, flip or extra sword attack.
```

### 077. Jump Rise and Apex Pose

Characters: **452 / 1000**. Mode: air pose transition.

```text
A sword fighter already airborne transitions from rising into a jump apex. Keep one knee leading, relax the trailing leg slightly and let the torso unfold from a forward lean into a controlled upright posture. The right sword hand remains outside the hip and the free arm balances naturally. As upward momentum fades, prepare the legs for descent. No root translation, ground contact, new takeoff or landing. Avoid an exaggerated frozen superhero pose.
```

### 078. Controlled Fall Loop

Characters: **471 / 1000**. Mode: air pose loop.

```text
A sword fighter holds a controlled falling posture with the knees softly bent beneath the hips, chest slightly forward and eyes tracking the ground ahead. Keep the sword outside the right leg and the free left arm extended modestly for balance. Use small responsive adjustments in the legs and shoulders without flailing. Start and end in matching airborne poses. No floor contact, landing, swimming motion or repeated jumps. The game supplies the actual downward travel.
```

### 079. Soft Landing

Characters: **391 / 1000**. Mode: landing contact.

```text
A sword fighter makes a light landing from a short jump. Contact the ground with slightly staggered feet, flex the ankles and knees briefly and let the hips absorb the impact without a deep crouch. Keep the sword low outside the body and the head steady. Recover directly into a ready stance. One small settling motion only, with no bounce, kneel, exaggerated arm spread or delayed recovery.
```

### 080. Heavy Landing

Characters: **427 / 1000**. Mode: landing contact.

```text
A sword fighter lands heavily from a high fall. Contact with both feet staggered, compress deeply through the knees and hips and fold the torso forward to absorb the force. The free left hand may briefly brace on the ground while the right hand keeps the sword clear of the feet. Pause in a visibly loaded crouch, then rise into guard. Show one substantial impact without rebounding, a second fall or an automatic sword strike.
```

### 081. Landing into Run

Characters: **440 / 1000**. Mode: contact-to-locomotion transition.

```text
A sword fighter lands from a forward jump and immediately converts the remaining momentum into running. The front foot contacts with a bent knee, the hips compress briefly and the other leg swings through into the first running stride. Keep the chest inclined forward and the sword outside the right hip. There is no stationary recovery or idle pause. Finish in a clear running contact pose suitable for a locomotion loop. One landing only.
```

### 082. Long-Fall Loss of Balance

Characters: **428 / 1000**. Mode: air pose loop.

```text
A sword fighter loses stable footing and falls through open space. Spread the free left arm for balance, bend and separate the legs unevenly and pitch the torso through small corrective motions. Keep the right-hand sword pointed away from the body. The character looks down with urgency but does not somersault repeatedly or swim in the air. Maintain a reusable falling state without a landing, floor impact or death transition.
```

### 083. Midair Lateral Evasion

Characters: **421 / 1000**. Mode: air pose, engine drives lateral burst.

```text
A sword fighter already airborne compresses the knees and sharply leans toward the character's left for a short lateral evasive burst. Keep the sword gathered close along the right side and bring the free forearm across the chest for balance. Extend one leg slightly after the burst to stabilize the body. Finish in a controlled fall-ready pose. No ground contact, takeoff, complete spin, winglike arm flapping or attack.
```

## Ledges, Cliffs, Floating Rocks and Walls

Generate these with the weapon sheathed or stowed so both hands are free. These are intentional traversal actions, not automatic animations whenever the character walks near an edge. For the requested catch, the waist begins below the reachable rim and the character faces the surface. In the game, held forward input plus valid contact should select the catch; the animation itself cannot test intent or surface geometry.

### 084. Falling Ledge Catch

Characters: **486 / 1000**. Mode: contact motion; reference ledge.

```text
A climber with both hands free falls close to a rock face and intentionally reaches for a reachable ledge directly ahead. Begin with the waist below the rim and both hands just below the top. Shoot both arms upward, hook the hands over the edge and absorb the downward momentum through bent elbows and a brief body swing. Bring the chest toward the wall and brace the boots against the rock. End hanging securely by both hands. No mantle yet, automatic standing pose or upward teleport.
```

### 085. Stable Ledge Hang

Characters: **453 / 1000**. Mode: contact hold.

```text
A climber hangs from a horizontal rock ledge with both hands fixed shoulder-width apart. Keep the waist clearly below the edge, elbows softly bent and chest close to the wall. Brace the boots lightly against the rock and make subtle breathing and weight adjustments without releasing either grip. Start and end in matching hanging poses. The weapon is stowed and both hands are free. No climbing onto the top, sideways travel or repeated reach gestures.
```

### 086. Floating-Rock Edge Mantle — Left Foot Then Right Foot

Characters: **493 / 1000**. Mode: contact motion; reference ledge.

```text
A climber begins hanging from a floating rock edge with both hands gripping the rim and the waist below it. Pull the chest toward the ledge, lift the LEFT knee first and place the left boot securely on the top surface. Press through both palms and the left leg, then bring the RIGHT foot onto the rock. Shift the hips above the support, pass through a low crouch and stand upright. Keep hand and foot contacts clear and sequential. No jump, hand teleport or both feet passing through the rock.
```

### 087. High-Cliff Pull-Up and Mantle

Characters: **484 / 1000**. Mode: contact motion; higher reference ledge.

```text
A climber hangs from a high cliff edge with the arms extended overhead, waist well below the rim and both boots braced against the wall. Pull the chest up with a strong shoulder and back effort, shift one forearm and then a palm over the lip, and raise the left knee onto the top. Push the hips above the edge, bring the right leg over and rise from a crouch. Show a heavier sustained effort than a small rock mantle. Maintain believable contacts without leaping directly to standing.
```

### 088. Low Obstacle Step-Vault

Characters: **455 / 1000**. Mode: contact motion; optional intentional vault.

```text
A fighter with the weapon stowed deliberately vaults a low waist-high stone obstacle. Place the left palm on the top, raise the right knee and step the right foot over while the left leg pushes from the ground. Transfer weight across the obstacle, bring the trailing leg through and land in a balanced ready stance. Keep the head looking toward the destination. This is a low step-vault from standing, not a hanging cliff pull-up or a high acrobatic jump.
```

### 089. Ledge Shimmy Left

Characters: **438 / 1000**. Mode: contact motion.

```text
A climber hangs from a rock ledge and moves sideways toward the character's left. Reach the left hand along the rim first, shift body weight under that grip and then bring the right hand across without crossing the arms. Slide the boots along the wall for support while keeping the waist below the edge. Repeat one clean lateral cycle with stable contacts. No mantle, jump, hand release with both hands at once or turn away from the rock.
```

### 090. Ledge Shimmy Right

Characters: **415 / 1000**. Mode: contact motion.

```text
A climber hanging from a horizontal rock edge moves toward the character's right. Lead with the right hand, transfer the torso beneath the new grip and then bring the left hand along the rim. Keep the boots supported against the wall and the pelvis below the ledge. Make one repeatable sideways cycle without crossing the arms or losing both hand contacts. No standing mantle, jump or unrelated upper-body flourish.
```

### 091. Deliberate Ledge Release

Characters: **405 / 1000**. Mode: contact-to-air transition.

```text
A climber hanging by both hands deliberately drops from a rock ledge. Look downward, relax the boots from the wall and release both grips in a controlled short sequence. Let the arms lower toward a balanced falling posture while the knees remain soft. End fully airborne with the body close to upright. The weapon stays stowed. No mantle attempt, backward somersault, ground landing or sudden upward push.
```

### 092. Wall-Climb Start

Characters: **442 / 1000**. Mode: contact motion; vertical wall reference.

```text
A fighter with both hands free begins climbing a rough vertical wall. Face the wall, place the left hand on a high reachable hold and the right hand on a lower supporting hold. Raise the right boot onto a foothold and push the hips upward while keeping the chest close to the surface. Finish with three supported contact points and the opposite hand ready to reach. No ledge mantle, running up a smooth wall or floating away from the surface.
```

### 093. Alternating Wall-Climb Loop

Characters: **478 / 1000**. Mode: contact motion; authored vertical reference travel.

```text
A climber ascends a rough vertical wall using alternating hands and feet. Reach the right hand upward while the left hand and both boots support the body, then press through the left leg to raise the hips. Transfer support and reach with the left hand as the opposite boot advances. Keep the chest near the wall and maintain at least three deliberate contacts through each weight shift. Produce a repeating climbing cycle, not a ladder mime, ledge pull-up or jump between holds.
```

### 094. Wall-Climb Crest Transition

Characters: **456 / 1000**. Mode: contact motion; wall-to-top transition.

```text
A climber ascending a wall reaches its upper lip. Secure both hands over the rim, keep one boot pressing the wall and pull the chest above the edge. Bring the left knee onto the top, press through both palms and rotate the hips forward. Advance the right leg, settle into a crouch and stand. The transition begins from active wall support rather than a free swinging hang. Show a clear sequence of contacts without a pop upward or a jump onto the platform.
```

### 095. Wall Push-Off Jump

Characters: **453 / 1000**. Mode: contact-to-air transition.

```text
A climber faces a wall with both hands and boots supported. Compress the knees toward the chest, release the hands and push powerfully away through both feet. Turn the head and shoulders toward the intended landing direction while the legs extend away from the wall. Gather into a controlled airborne posture after the push. The weapon remains stowed. One deliberate wall push-off, no repeated wall runs, backwards somersault or landing within the clip.
```

### 096. Failed Grip Slip

Characters: **451 / 1000**. Mode: contact-to-air transition.

```text
A climber hanging near a rock edge loses one handhold unexpectedly. Let one shoulder drop and the body swing briefly under the remaining grip, reach once with the free hand and fail to recover. Release the final grip and transition into a falling posture with both arms balancing. Keep the waist below the rim throughout. No successful mantle, repeated dangling loop, upward teleport or ground impact. The sequence should read as a clear failed catch.
```

## Locomotion, Defense, Reactions and Soulslike Utility

### 097. Alert Sword Combat Idle

Characters: **434 / 1000**. Mode: in place.

```text
A right-handed sword fighter waits in an alert combat stance. Keep the left foot slightly forward, knees relaxed and the sword held near the right hip with the blade angled away from the body. The free left hand protects the torso. Show subtle breathing and small weight shifts without moving the feet or changing heading. Keep the gaze forward. Start and end in matching ready poses, without an attack, flourish or casual relaxation.
```

### 098. Exhausted Combat Idle

Characters: **447 / 1000**. Mode: in place.

```text
An exhausted sword fighter remains standing and tries to maintain combat readiness. Let the shoulders sag, the chest breathe more heavily and the knees flex under fatigue while the right hand keeps the sword low and clear of the legs. The free hand briefly hovers near the abdomen without dropping guard completely. Keep the feet planted and attention forward. Produce a restrained reusable fatigue loop, not a collapse, injury pantomime or death.
```

### 099. Guarded Forward Walk

Characters: **421 / 1000**. Mode: in-place locomotion.

```text
A sword fighter advances cautiously in a repeating forward walk cycle. Lead with the left foot, keep the hips low and maintain a compact right-handed weapon guard. Use measured heel-to-toe steps with deliberate weight transfer, without crossing the feet. The head tracks the opponent ahead while the shoulders remain controlled. Match the first and last gait poses for a loop. No attack, turn, running burst or idle stop.
```

### 100. Guarded Left Strafe

Characters: **413 / 1000**. Mode: in-place lateral locomotion.

```text
A sword fighter circles toward the character's left while keeping the chest and gaze aimed forward at an opponent. Step left first, transfer weight and bring the right foot along without crossing the legs. Keep the knees bent and the right-hand sword in a stable guard. Repeat a smooth lateral cycle with minimal vertical bounce. Do not turn the whole body into forward walking, add an attack or pause at the end.
```

### 101. Guarded Right Strafe

Characters: **404 / 1000**. Mode: in-place lateral locomotion.

```text
A sword fighter circles toward the character's right while keeping the chest aimed at the opponent ahead. Lead with the right foot, shift the hips and bring the left foot along without crossing the legs. Keep the right-hand sword steady near guard and the free hand protected. Repeat a smooth low lateral stepping cycle. No body turn into ordinary forward walking, attack, extra hop or stationary ending.
```

### 102. Guarded Backward Walk

Characters: **414 / 1000**. Mode: in-place backward locomotion.

```text
A sword fighter retreats in measured backward steps while staying focused on the opponent ahead. Move the rear foot first, shift weight carefully and let the front foot follow without crossing. Keep the knees soft, torso upright and sword ready in the right hand. Use a controlled repeating gait with subtle defensive tension. Do not turn away, sprint backward, trip or add a sword swing. Match the loop endpoints.
```

### 103. Forward Run Loop

Characters: **428 / 1000**. Mode: in-place locomotion.

```text
A sword fighter runs forward at a steady combat pace. Alternate clear foot contacts and flight phases, leaning the torso slightly into motion. Keep the right sword hand low outside the hip with the blade safely trailing, while the free left arm provides a compact counter-swing. Maintain the same heading and a stable head. Produce a continuous repeatable run cycle without drawing, attacking, jumping or decelerating into idle.
```

### 104. Maximum-Speed Sprint Loop

Characters: **468 / 1000**. Mode: in-place locomotion.

```text
A sword fighter sprints at maximum speed with a pronounced forward body lean, forceful knee drive and long powerful rear-leg extension. Keep ground contacts quick and the head focused ahead. Hold the sword low and safely outside the right leg rather than swinging it across the body; the free arm counterbalances vigorously. Use a strong athletic rhythm with clear acceleration intent, without exaggerated bounding, attacking or slowing down. Match the loop endpoints.
```

### 105. Sprint Stop

Characters: **387 / 1000**. Mode: contact braking transition.

```text
A sword fighter brakes from a fast sprint. Plant one foot ahead of the hips, bend the knee deeply and let the trailing foot step in to catch the remaining momentum. The torso rocks slightly back before settling upright and the free arm balances the stop. Keep the sword outside the right side. Finish in a guarded stance with no extra running steps, turn, attack or theatrical skid pose.
```

### 106. Fast 180-Degree Pivot

Characters: **414 / 1000**. Mode: one-shot; authored yaw turn.

```text
A sword fighter rapidly turns one hundred eighty degrees to face a threat behind. Turn the head first, plant a foot and rotate the hips and shoulders through a compact grounded pivot. Reposition the other foot into a stable staggered guard. Keep the sword close and clear of the body throughout. Finish facing the new direction without continuing to spin, jumping, swinging the weapon or taking extra travel steps.
```

### 107. Raise Sword Guard

Characters: **362 / 1000**. Mode: one-shot, in place.

```text
A sword fighter snaps from low ready into a protective two-handed guard. Bring the left hand below the right on the handle, lift the blade diagonally in front of the upper body and bend the knees slightly. Keep the elbows flexed and the eyes able to see past the weapon. Finish in a firm defensive hold. No parry sweep, attack, shield appearing or backward step.
```

### 108. Sustained Sword Guard

Characters: **423 / 1000**. Mode: in-place hold.

```text
A sword fighter maintains a compact two-handed defensive guard with the blade angled across the upper body. Keep the left hand below the right on the handle, elbows bent, shoulders down and knees loaded. Show small breathing and balance adjustments while the hands remain stable. Keep the same facing and planted feet. Start and end in matching guard poses. No incoming-hit recoil, attack release or repeated guard raising.
```

### 109. Block Impact Recoil

Characters: **436 / 1000**. Mode: one-shot, in place.

```text
A sword fighter already holding a two-handed guard absorbs one forceful strike from ahead. Let the blade and bent elbows recoil a short distance toward the chest while the knees and hips compress to resist. Keep both hands fixed on the handle and the feet grounded. Recover to the original guard without dropping the weapon. The impact travels through the whole stance, not just the wrists. No counterattack, fall or repeated flinching.
```

### 110. Precise Sword Parry

Characters: **447 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter makes one precise outward parry against an imagined incoming strike. Shift weight slightly, rotate the forearm and guide the blade across the front with a short decisive deflection, keeping the elbow near the body. The free left hand stays protected. Finish with the weapon ready for a counter rather than overextended. The motion is small and timed, without a wide attack swing, full body turn or automatic follow-up.
```

### 111. Brief Stagger

Characters: **418 / 1000**. Mode: one-shot, in place.

```text
A sword fighter suffers one brief staggering impact to the upper torso. The shoulders recoil, the knees soften and the head follows the chest with a small delay. Keep the sword in the right hand and prevent the blade from crossing the legs. Recover into a guarded stance after one visible loss of balance. The reaction is interruptible and compact, not a long stun, backward launch, repeated shaking or death collapse.
```

### 112. Guard Break

Characters: **420 / 1000**. Mode: one-shot, in place.

```text
A sword fighter's two-handed guard is overwhelmed by a heavy frontal impact. Push the blade and arms outward, open the chest and force the hips backward into an unbalanced stance. Let one foot catch the weight while the shoulders slump and the head dips briefly. Keep the sword held securely, but leave the torso visibly exposed before a slow attempt to recover. No counterattack, complete fall or repeated block recoil.
```

### 113. Light Frontal Hit Reaction

Characters: **399 / 1000**. Mode: one-shot, in place.

```text
A sword fighter takes one quick hit to the front of the torso. Contract the abdomen, draw one shoulder inward and let the knees flex slightly while keeping both feet under the body. The right-hand sword remains safely outside the hip and the free hand reacts briefly toward the impact. Recover directly into guard. No backward launch, long dramatic stagger, repeated flinch or falling to the ground.
```

### 114. Rear Hit Reaction

Characters: **392 / 1000**. Mode: one-shot, in place.

```text
A sword fighter receives an unexpected strike to the upper back. Jolt the chest forward, draw the shoulders inward and take one small stabilizing step without turning completely around. Keep the right-hand sword clear of the legs and bring the free arm forward to protect balance. Recover toward guard after one sharp reaction. No full spin, intentional dodge, forward roll or death collapse.
```

### 115. Upward Launch Reaction

Characters: **427 / 1000**. Mode: air reaction, engine drives launch.

```text
A sword fighter is struck upward from below and loses ground contact involuntarily. Let the pelvis rise first, arch the torso briefly and allow the arms and legs to lag behind the sudden force. Keep the sword in the right hand, pointed away from the body. Recover from the initial arch into an unstable airborne posture ready to fall. No voluntary crouch-and-jump preparation, attack, acrobatic flip or landing within the clip.
```

### 116. Heavy Backward Knockdown

Characters: **430 / 1000**. Mode: engine-driven knockback/contact reference.

```text
A sword fighter is knocked backward by a heavy frontal impact. The chest recoils, the feet lose stable support and the body drops onto the back and shoulder with a protective chin tuck. Keep the sword arm outside the torso and avoid landing on the blade. End lying on the ground with a small residual settling motion. Do not get up, perform an intentional dodge roll or bounce into another fall. This is one involuntary knockdown.
```

### 117. Ground Recovery to Guard

Characters: **411 / 1000**. Mode: ground contact.

```text
A sword fighter begins lying on the back after a knockdown. Roll onto one hip, plant the free left palm and bring one knee underneath the body. Keep the right-hand sword safely outside the legs. Push through the grounded hand and planted foot, rise from a low crouch and regain combat guard. Show a clear weight-bearing recovery without levitating upright, adding a dodge roll, attacking or dropping the weapon.
```

### 118. Forward Death Collapse

Characters: **435 / 1000**. Mode: contact motion.

```text
A mortally wounded sword fighter loses strength while standing. Let the knees buckle, the torso fold and one hand reach instinctively toward the ground. Collapse forward onto a forearm and side, keeping the sword outside the torso, then settle into a motionless final pose. The movement should feel heavy and irreversible rather than like a controlled kneel. No recovery, repeated twitching, disappearance or return to idle at the end.
```

### 119. Backward Death Collapse

Characters: **406 / 1000**. Mode: contact motion.

```text
A sword fighter suffers a fatal frontal blow. Recoil through the chest, lose support in the legs and fall backward with the head protected by a chin tuck. Let the hips and shoulder absorb the ground contact in sequence, keeping the sword arm away from the body. Settle into a still lifeless pose and remain there. No standing recovery, rolling escape, dramatic airborne spin or reset to the opening stance.
```

### 120. Healing Item Use

Characters: **452 / 1000**. Mode: one-shot, in place.

```text
A sword fighter pauses in a cautious stance and uses a small healing flask with the free left hand. Reach to the belt, bring the closed grip toward the mouth, tilt the head and wrist for one quick drink, then lower the hand back toward the belt. Keep the right-hand sword lowered outside the body and maintain grounded balance. Finish returning to guard. One deliberate use, without an actual prop requirement, repeated drinking or celebratory gesture.
```

### 121. Heavy Lever Interaction

Characters: **435 / 1000**. Mode: contact motion; weapon stowed.

```text
A fighter with both hands free grips an imagined heavy lever in front at chest height. Brace the feet, bend the knees and lean backward through the hips while pulling the handle down with both arms. Show resistance in the shoulders before the mechanism gives way, then settle the weight and release the hands. End standing balanced. Animate one clear interaction without spawning machinery, jumping, turning away or repeating the pull.
```

### 122. Checkpoint Kneel

Characters: **438 / 1000**. Mode: ground contact; weapon stowed.

```text
A weary fighter deliberately kneels at a resting point. Lower onto the right knee, place the other foot firmly ahead and settle the hips with both hands relaxed near the thighs. Bow the head slightly and release tension through the shoulders. Finish in a calm stable kneeling pose with subtle breathing. This is an intentional rest, not a wound reaction or death. No sudden standing recovery, visible magical effects or repeated kneeling.
```

### 123. Combat Sword Draw

Characters: **428 / 1000**. Mode: one-shot, in place.

```text
A right-handed fighter draws a sword from a scabbard at the left hip. The left hand stabilizes the scabbard while the right hand crosses the abdomen, grips the handle and pulls the blade clear along a continuous line away from the body. Turn the hips slightly to create clearance and finish in a balanced right-handed combat guard. No attacking draw cut, flourish, weapon passing through the torso or duplicate sheathing action.
```

### 124. Quick Combat Sheathe

Characters: **417 / 1000**. Mode: one-shot, in place.

```text
A right-handed sword fighter returns the blade to a scabbard at the left hip with a concise practical motion. Bring the sword in front at a safe angle, let the left hand guide the scabbard mouth and align the blade before sliding it along one insertion axis. Finish with both hands relaxed near the belt in an upright ready stance. No theatrical pause, extra slash, wrist inversion or blade crossing through the body.
```

### 125. Frontal Riposte Finisher

Characters: **495 / 1000**. Mode: paired-contact reference; attacker only.

```text
A sword fighter executes one deliberate riposte against a staggered opponent directly ahead. Gather the sword near the right ribs, brace the left hand below the right on the handle and drive a strong forward thrust at torso height. Hold the extended posture briefly, then pull the blade straight back and regain balance. Keep the feet grounded and the action controlled. Animate only the attacking character, without creating an opponent, adding gore, twisting the blade or repeating the thrust.
```

### 126. Rear Critical Strike

Characters: **453 / 1000**. Mode: paired-contact reference; attacker only.

```text
A sword fighter delivers one precise critical attack toward the back of an imagined opponent standing directly ahead. Step into a compact stable stance, chamber the right-hand sword close and thrust forward at waist-to-torso height. The left hand supports the handle below the right. Pause for a brief committed extension, then withdraw along the same line and step back into guard. No visible opponent, gore, repeated stabbing or exaggerated body spin.
```

### 127. Break Free from Restraint

Characters: **430 / 1000**. Mode: one-shot, in place.

```text
A fighter struggles briefly against a restraint around the upper body. Brace the feet wide, pull the elbows inward, twist the shoulders one way and then sharply drive them outward with a strong leg extension. Keep the head protected and the torso balanced as the resistance releases. End staggered but upright, ready to regain guard. The weapon is stowed. No actual ropes, large explosion, floating body or repeated struggle loop.
```

### 128. Restrained Victory and Relief

Characters: **453 / 1000**. Mode: one-shot, in place.

```text
A sword fighter realizes the battle is over. Keep the sword lowered safely at the right side, release tension through the shoulders and take one deep settling breath. Straighten slowly from combat readiness, glance toward the defeated threat and make a small composed nod. Finish standing relaxed but alert. The mood is relief after a difficult fight, not dancing or exaggerated cheering. No weapon flourish, full turn, kneeling or repeated celebration.
```

## Assembly and selection notes

- **Jump → side slide → cut:** use 057 as the whole-action reference, or combine 075/077 → a trimmed 079 landing → 058 or 059. Keep the airborne, contact and sliding phases separate in gameplay so the jump arc and collision remain authoritative.
- **Heavy attack:** 053 is the complete reference. For held-charge gameplay, use 054 → 055 → 056. Add impact timing only after the actual blade path is reviewed. A brief visual hit-stop belongs at contact, not in the source animation.
- **Chain → Water-Surface Slash:** use 034 → 035 → 036 → 037/038 → 039 → 040; 041 is a complete reference take. Choose the slash only on the appropriate enemy-arrival condition. Terrain arrival should use 039 → 084 when a valid intentional ledge catch is available, rather than slashing automatically into a rock.
- **Ledge traversal:** 084 → 085 → 086 for the floating rocks; use 087 for a deeper hanging cliff climb. For a true wall, use 092 → 093 → 094. Use 089/090 for shimmying and 091 for a deliberate drop. Scale and align contacts to the actual geometry instead of stretching arms across unreachable gaps.
- **Single-handed and two-handed attacks:** keep separate grip profiles. Two-handed clips require a real handle long enough for both hands and a checked supporting-hand contact. Do not force the same left-hand pose onto every attack.
- **Loop families:** 002, 006, 034, 038, 055, 078, 082, 085, 089, 090, 093, 097–104 and 108 are holds or loops. Trim a clean period and repair the seam before enabling loop playback.
- **Engine ownership:** sprint, jump, dodge, attack combos, AI and traversal gameplay remain owned by their existing systems. These clips supply presentation; optional new moves require gameplay agreement and should be previewed separately first.

## Review checklist before accepting a take

1. The motion performs the requested number of attacks and preserves right-handedness.
2. The intended cutting direction is correct from the character's perspective, especially 040: LEFT to RIGHT, level across the front.
3. Heavy strikes transfer force from feet through hips, torso and arms; quick cuts have brief fast strike windows rather than uniformly slow playback.
4. The hand grip is stable after the actual weapon is attached, and the blade clears the body and ground.
5. Feet do not slide at planted contacts; hands and boots stay on reachable reference contacts during climbing.
6. Loop endpoints match; one-shots end in the required next-state pose rather than an unwanted automatic idle.
7. Air clips do not insert extra jumps or landings, and root motion does not duplicate scripted displacement.
8. No camera animation, visual teleport, chain geometry, damage logic or collision behavior is assumed to exist inside a body-motion clip.
9. Hair, tail, clothing and fingers are checked on the real exported rig; omitted bones require a separate solution.
10. Save approved source takes and export skeletal animation before applying irreversible cleanup. Keep candidate names tied to the numbers in this document.
