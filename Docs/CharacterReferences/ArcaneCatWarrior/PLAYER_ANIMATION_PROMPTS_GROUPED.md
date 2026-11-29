# Player Animation Prompts - 64 Complete Sequences, 1000-Character Limit

This is the recommended generation list. Copy only the text inside one numbered block. Each block is one complete English prompt, including its preparation, action and recovery where appropriate. Prompts have no durations or timestamps.

## Copying rules

- Every prompt is at most 1000 characters INCLUDING spaces and punctuation. The supplied limit example contains exactly 1000 characters, counting its internal line breaks but excluding the code fences and the final newline. These revised prompts are single paragraphs, avoiding line-ending differences.
- The character count appears outside each copyable block. Separate TXT files contain ONLY the prompt body, without a title, metadata, code fences or a trailing newline.
- Action order is described in natural language. Connected actions flow through preparation, execution and recovery without resetting to idle. Speed comes from short explosive strikes contrasted with controlled anticipation and follow-through.
- Left and right refer to the CHARACTER. The fighter is right-handed, with the scabbard at the left hip. The left hand goes below the right for two-handed grips. Attach the real sword afterward and check grip and blade clearance.
- Skill 1 remains three large sections: 01 grounded draw-dash/charge/release, 02 aerial combination, 03 descent/sheathing/landing. Skills 2, 3 and 4 each remain one complete prompt. The current game can reuse the aerial mechanics for its existing passes; this text does not change gameplay attack counts.
- The game supplies travel, blink placement, visibility and collision. Preserve local body motion while avoiding duplicate scripted and baked root displacement. Check exported contacts and poses on the actual rig.
- Climbing uses reachable reference geometry, a stowed weapon and free hands. Align real hand and foot contacts in the engine. Catching a ledge requires the intended gameplay conditions; the animation cannot detect player input or rock geometry.
- Independent loops remain only for variable-duration locomotion, falling, hanging, shimmying and idle states. Optional moves remain proposals, not newly implemented gameplay.

## Generation map

| Numbers | Complete action families |
| --- | --- |
| 01-03 | Skill 1: grounded entry/charge, aerial cuts, descent/sheathing/landing |
| 04-06 | Complete Skills 2, 3 and 4 |
| 07-10 | Chain attack, chain-to-mantle, target fling, failed cast |
| 11-25 | Sword attacks and complete combo sequences |
| 26-37 | Evasions, jumping, landing and air movement |
| 38-46 | Cliff, floating-rock and wall traversal |
| 47-55 | Locomotion/idle loops and stop-turn transition |
| 56-64 | Defense, reactions, healing, death, drawing and sheathing |

### 01. Skill 1 — Low Draw-Dash, Upward Launch, Overhead Charge and Release

Characters: **864 / 1000**. Type: continuous grounded skill sequence. Start: combat guard, sword sheathed at left hip. End: sword low across the left side, legs loaded for the aerial section.

```text
A right-handed sword fighter lowers the hips and leans forward, right hand gripping the sword at the left hip and left hand bracing the scabbard. Burst into a low sprint with powerful knee drive, keeping both hands at the draw position. Plant the leading foot and draw one accelerating upward cut through the space ahead, extending the legs and hips. Stay grounded and flow into a wide stance, guiding about three controlled sword circles above the head with the right arm while the left hand balances near the chest. Build tension through the back and legs without spinning the body. Gather the blade high and release one explosive diagonal cut from high right to low left, hips leading the shoulders and blade. End with the sword low across the left side and knees loaded for the aerial follow-up. Connect every phase without an idle pause, extra attack or jump.
```

### 02. Skill 1 — Continuous Aerial Blink-Cut Combination

Characters: **904 / 1000**. Type: continuous airborne attack sequence; the engine supplies flight and blink placement. Start: already airborne, sword low on left. End: final sword follow-through, legs beginning to extend for descent.

```text
A right-handed fighter begins airborne, sword low on the left and knees tucked. Compress into a streamlined dash pose, one knee leading and the other leg trailing. Flow through eight cuts: left-to-right horizontal, right-to-left horizontal, low-left to high-right rising, high-right to low-left descending, another left-to-right pass, a right-to-left return, a rising diagonal and a stronger two-handed descending finisher. Between cuts, tuck the legs and redirect the head, shoulders and hips toward each new pass; alternate the legs to counterbalance. Keep the right-hand grip fixed, with the left hand joining below it only for the finisher. Make each strike snap through its center after a compact torso coil, with no idle resets or full-body spins. Finish upright in midair, blade beside the right hip and legs extending for descent. No takeoff, floor contact, landing or actual disappearing frames.
```

### 03. Skill 1 — Descent, Sheathing, Single Landing and Final Hold

Characters: **847 / 1000**. Type: continuous recovery. Start: airborne and upright, sword beside right hip. End: standing with weapon sheathed.

```text
A right-handed sword fighter begins airborne after the final cut, upright with the blade beside the right hip and legs extending downward. Regain a controlled descending posture and bring the sword safely in front while the left hand steadies the scabbard at the left hip. Align the blade with its opening and guide it along one clean insertion axis during descent, keeping the wrist natural and the blade clear of the abdomen. Finish sheathing as the knees prepare for contact. Land exactly once with staggered feet, absorbing the force through the ankles, knees and hips without bouncing. Rise slightly into a composed planted stance, rest the right hand on the sheathed handle and release tension with one settling breath. Keep looking ahead. Connect descent, sheathing and landing smoothly without another jump, attack, turn or recovery cycle.
```

### 04. Skill 2 — Pounce, Double Cut, Retreat and Landing

Characters: **949 / 1000**. Type: complete skill. Start/end: combat guard.

```text
Create one continuous right-handed sword skill with no idle breaks between its phases. Compress into a low pounce stance, loading the ankles, knees and hips while the sword stays close to the right side. Spring forward in a short athletic leap. Drive the leading knee, trail the other leg and gather the sword into a compact high guard while tracking the target. As the feet gather beneath the body, snap a descending diagonal cut from high right to low left. Reverse the hip rotation immediately into a rising return cut from low left to high right. Exactly two cuts, with fast blade acceleration and no extra flourish. Push backward into a retreating hop while keeping the chest toward the opponent and the blade across the front for protection. Land once with staggered feet, absorb the backward momentum and recover directly into low combat guard. Keep the weapon in the right hand, preserve momentum and avoid flips, spinning or a third attack.
```

### 05. Skill 3 — Crescent Dash, Passing Cut and Brake

Characters: **826 / 1000**. Type: complete skill. Start/end: combat guard.

```text
Create one continuous right-handed dashing sword attack. Lower the hips and coil the torso, gathering the sword across the left waist. Load the rear leg with the head fixed on the opponent. Drive forward in one low explosive dash and release a broad level cut from the character's left to right. The hips initiate, shoulders follow and the blade snaps through the space ahead. Keep the free hand protected and the blade clear of the knees. Finish beyond the imagined target, plant the forward foot and sink through the knee to brake. Let the shoulders complete the follow-through while the trailing foot catches the weight. Gather the sword from the right side into a balanced ready guard without turning away or retreating. One pass-through attack only. No jump, full body spin, second cut, idle pause or automatic sheathing.
```

### 06. Skill 4 — Rise, Airborne X Double Cut and Recovery

Characters: **913 / 1000**. Type: complete reference with a visible return. Start/end: combat guard.

```text
Create one continuous aerial sword skill for a right-handed fighter. Load both legs in a short combat crouch and gather the sword beside the right shoulder. Spring upward toward a point above an imagined opponent. Drive one knee, trail the other leg and aim the chest toward the target below and ahead. Gather briefly at the apex with bent knees and the sword in high guard. This is a passing preparation, not a frozen pose. Deliver exactly two extremely fast crossing diagonal cuts: high right to low left, then high left to low right, tracing an X in the space ahead. Keep the right-hand grip fixed and use the legs to counterbalance. Flow into a controlled upright descent with the sword low and outside the legs. Prepare the feet under the hips. Land exactly once, compress through the knees and recover into a ready guard. No third strike, somersault, midair running, added jump or idle reset between phases.
```

### 07. Chain Self-Pull into Fast Left-to-Right Water-Surface Slash

Characters: **906 / 1000**. Type: full chain attack. Start/end: combat guard.

```text
A right-handed sword fighter aims the left wrist at a target, snaps the arm forward to launch an imagined chain and braces as it catches. Be pulled rapidly through the air with the left shoulder leading, hips and bent legs trailing, and the sword held clear of the right leg. At arrival, gather the feet beneath the hips, fold the left arm inward and bring the right-hand sword across to the LEFT waist without stopping the momentum. Drive the hips and snap one extremely fast HORIZONTAL cut from the character's LEFT to RIGHT, parallel to a calm water surface. Keep the free hand protected and the blade level, never diagonal. Finish outside the right side, absorb the remaining momentum through the knees and recover into guard. One continuous launch, pull, arrival and slash; no idle gap, spin, extra cut, midair running or second launch. Animate the fighter only; no chain or opponent mesh is required.
```

### 08. Chain Self-Pull into Rock-Edge Catch and Mantle

Characters: **875 / 1000**. Type: full traversal reference. Weapon stowed, both hands free.

```text
With the weapon stowed, aim the left wrist toward a rock ledge and launch an imagined chain. Catch tension and be pulled through the air, left shoulder leading and knees gathered. Approach facing the rock with the waist BELOW the reachable rim. Place both hands over the edge, absorb the pull through bent elbows and brace the boots against the wall. Pull the chest higher, lift the LEFT knee first and plant the left boot securely on top while both hands support the body. Push through the palms and left leg, move the hips above the rim and bring the RIGHT foot onto the rock. Settle into a low crouch and stand balanced, releasing the hands only when the legs support the weight. Connect the pull and climb without an idle stop, upward teleport, sword swing or extra jump. Keep hand and foot contacts clear; do not move both feet at once or pass the legs through the rock.
```

### 09. Chain Enemy Pull and Directional Fling

Characters: **853 / 1000**. Type: complete target manipulation gesture.

```text
Create one continuous chain manipulation action for a right-handed sword fighter. The left hand controls the imagined chain; the sword stays safely in the right hand. Extend the left arm toward a target and brace in a staggered stance as tension catches. Haul the target closer by drawing the left elbow toward the ribs and shifting weight into the rear leg. Show resistance through the back and hips, not a loose arm wave. Load the hips slightly toward the right, keeping the sword protected beside the right hip. Pivot through the feet and sweep the left arm toward the character's left in one powerful fling, letting the torso follow the release. Retract the left arm and settle into guard, absorbing the loss of tension through both knees. Animate only this character. No visible chain, enemy, full body spin, extra pull or sword strike is required.
```

### 10. Failed Chain Launch and Immediate Recovery

Characters: **591 / 1000**. Type: complete failed cast.

```text
Create one continuous failed chain cast for a right-handed sword fighter. Aim the left forearm toward a target while keeping the sword low in the right hand. Snap the left arm forward and brace the knees as if expecting a chain to catch. The expected tension fails. Let the left shoulder overshoot slightly and make one small stabilizing weight shift without falling or stepping wildly. Retract the left arm, recenter the hips and return directly to combat guard. No second launch, attack, prolonged stun, visible projectile or dramatic collapse. Keep the recovery responsive and economical.
```

### 11. Three-Hit Light Sword Combo

Characters: **750 / 1000**. Type: complete three-hit combo.

```text
Create one continuous right-handed sword combo with exactly three attacks. Load a compact right-side guard with a small hip coil. Snap a descending forehand from high right to low left, finishing in the chamber for the next cut. Reverse the hips and deliver a fast returning cut from low left to high right. Keep a stable right-hand grip and no idle pause. Join the left hand below the right on the handle and load a heavier finish through the rear leg. Drive one committed downward diagonal finisher, using the hips and torso before the arms accelerate. Absorb the follow-through through the front knee and regain combat guard. The first two hits are quick; the third has more weight and a longer settling recovery. No fourth hit or whole-body spin.
```

### 12. Fast Vertical Chop with Preparation and Recovery

Characters: **594 / 1000**. Type: complete single attack.

```text
Create one continuous fast right-handed vertical sword chop. Lift the sword into a compact guard above the forehead while lowering the hips slightly. Keep the left hand protected. Snap the blade down through the centerline with a short hip drop and shoulder drive. Make this interval distinctly faster than the preparation. Control the low follow-through through bent knees without allowing the blade to reach the feet. Gather the sword back into ready guard. Exactly one cut. No prolonged overhead windup, extra attack, jump or full-body turn. Keep the motion crisp rather than uniformly slow.
```

### 13. Fast Level Left-to-Right Slash

Characters: **597 / 1000**. Type: complete single attack, compatible with the chain arrival slash.

```text
Create one continuous right-handed horizontal sword slash. Gather the sword across the LEFT waist and coil the hips, with knees soft and the free hand protected. Drive the hips and snap one very fast level cut from the character's LEFT to RIGHT across the space ahead. Keep the cutting path parallel to a calm water surface, never diagonal. Finish with the blade safely outside the right side and let the shoulders settle behind the hip rotation. Recenter the weight and return into a compact guard. One clean attack, no spin, second cut, hand swap or sweeping arm motion at a constant slow speed.
```

### 14. Heavy Overhead Cleave — Complete Action

Characters: **860 / 1000**. Type: complete heavy attack.

```text
Create one continuous powerful two-handed overhead sword cleave. Keep the left hand below the right on the same handle. Widen the stance, sink the hips and gather both hands onto the handle. Shift weight into the rear leg. Raise the sword behind and above the head with bent elbows and a visibly loaded back. Keep the eyes on the target and let tension build without freezing. Explode through the rear foot, hips and torso, then pull both hands sharply downward to drive the blade through the centerline. This is the fastest and most forceful part. Commit into a deep low follow-through, with the front knee absorbing the momentum and the chest following the blade. Keep the blade ahead of the feet. Recover the stance and gather the sword into guard. Show force traveling through the whole body. No arm-only slow swing, jump, second attack or triumphant pose.
```

### 15. Charged Heavy Attack — Windup, Hold and Release

Characters: **768 / 1000**. Type: complete charge reference; its middle hold can be looped later.

```text
Create one continuous charged two-handed sword attack. The left hand stays below the right on one handle. Sink into a wide stance and lift the blade behind the head, loading the rear leg and upper back. Sustain the high charged posture with subtle breathing and controlled tension. Keep hands stable, elbows naturally bent and both feet planted. Do not repeat the windup or bounce. Release explosively from the legs and hips into one fast downward cleave. The shoulders follow the waist and the blade accelerates last. Absorb the committed low follow-through through the front leg, keeping the blade clear of the feet. Recover smoothly into combat guard. The long charge contrasts with a brief violent strike. No second attack, whole-body spin or reset between phases.
```

### 16. Forward Jump into Left Sliding Slash

Characters: **812 / 1000**. Type: complete jump-slide-cut combination.

```text
Create one continuous right-handed sword combination, keeping the chest oriented toward an opponent ahead. Load the legs briefly from a moving combat stance. Jump forward athletically with one knee leading and the sword close to the right side. No flip. Land low and immediately redirect the remaining momentum into a slide toward the character's LEFT. Do not stop upright between the jump and slide. Coil the hips and gather the sword across the left waist while the right knee folds beneath the body and the left leg reaches toward the slide. Deliver one very fast horizontal LEFT-to-RIGHT cut during the slide, keeping the blade above both knees. Plant the left foot, catch the remaining momentum and rise into combat guard. One jump, one left slide and one cut, connected without an idle break or added spin.
```

### 17. Forward Jump into Right Sliding Slash

Characters: **731 / 1000**. Type: complete mirrored traversal, right-handed attack retained.

```text
Create one continuous sword combination for a right-handed fighter facing an opponent ahead. Compress the legs into a short moving jump preparation. Make an athletic forward jump with the sword kept clear of the legs. Land low and flow immediately into a slide toward the character's RIGHT. Maintain the chest toward the opponent. Chamber the sword outside the right shoulder, keeping the free left hand protected and the blade above the knees. Snap one horizontal RIGHT-to-LEFT cut during the slide, supported by a sharp hip rotation. Plant the right foot, bring the legs beneath the hips and rise into a balanced guard. Keep the sword in the right hand. No idle break, extra cut, sideways somersault or mirrored weapon-hand swap.
```

### 18. Sprint into Slide Kick and Stand

Characters: **618 / 1000**. Type: complete slide kick.

```text
Create one continuous slide kick for a right-handed sword fighter. Take two forceful running strides, with the blade held safely outside the right hip. Drop the hips, extend the left leg forward with the heel leading and fold the right leg beneath the body. Continue in a low forward slide, torso leaning back only enough for balance. Hold the right-hand sword above and outside both legs, never dragging the blade on the ground. Pull the extended leg back underneath the hips and plant the foot. Push up into low combat guard. One deliberate slide kick only. No sword strike, repeated slide or collapse onto the back.
```

### 19. Running Passing Slash and Recovery

Characters: **578 / 1000**. Type: complete running attack.

```text
Create one continuous running sword attack for a right-handed fighter. Run forward with a stable head, compact free-arm counter-swing and the sword low outside the right side. Plant a strong leading step and coil the hips without losing forward intent. Snap one diagonal cut from high right to low left, accelerating through the torso and shoulder in sequence. Let the rear foot follow through and absorb the cut into a balanced passing stance. Regain combat guard, ready either to keep moving or stop. No stationary pause before the strike, second hit, full spin or extra jump.
```

### 20. Forward Roll into Rising Countercut

Characters: **635 / 1000**. Type: complete evasive counter.

```text
Create one continuous forward roll and countercut for a right-handed sword fighter. Drop the hips and tuck the chin, keeping the sword outside the rolling path. Roll once diagonally over the shoulder and upper back without loading the neck or passing the blade beneath the torso. Gather the feet under the hips into a low recovery crouch, supported briefly by the free left hand if needed. Drive upward from the legs into one rising sword cut from low left to high right. Settle the high follow-through and recover into guard. Connect the roll recovery directly into the attack. No idle pause, second roll, acrobatic flip or extra cut.
```

### 21. Backstep into Thrust Counter

Characters: **582 / 1000**. Type: complete retreat-and-counter.

```text
Create one continuous right-handed sword counterattack. Make one short backward evasive step without turning the chest away from the opponent. Compress into the rear leg and chamber the sword close to the right ribs, with the wrist aligned behind the blade. Spring forward through the hips and extend one fast straight thrust at torso height. The free left hand stays clear. Withdraw the weapon along the same line, letting the front knee absorb the commitment. Return into combat guard. Keep the retreat and counter connected. No spin, sweeping cut, long leap or additional strike.
```

### 22. Jump, Airborne Light Cut and Landing

Characters: **563 / 1000**. Type: complete light jump attack.

```text
Create one continuous right-handed jumping sword attack. Load a short athletic jump from combat guard. Push off and gather one knee while keeping the sword close to the right shoulder. While airborne, snap one compact horizontal cut from right to left. Counterbalance with a small leg scissor and a protected free hand. Let the blade finish on the left, bring the feet beneath the hips and descend in control. Land once with staggered feet, absorb through the knees and return to guard. No full spin, second jump, extra sword strike or floating pause at the apex.
```

### 23. Jump into Heavy Plunging Cleave

Characters: **658 / 1000**. Type: complete heavy jump attack.

```text
Create one continuous heavy jumping sword attack. Both hands grip one handle with the left below the right. Sink through the hips and gather the blade into a two-handed guard. Jump upward, fold the knees and raise the blade behind the head while keeping the gaze on the target ahead. Uncoil into a violent descending cleave. The hips and abdomen lead the arms as the blade accelerates downward. Land once in a deep staggered stance, with the sword finishing ahead of the feet rather than beneath them. Absorb the force through the legs and recover deliberately into guard. One jump and one committed strike, without a bounce, repeated slam or second landing.
```

### 24. Single Turning Sweep and Recovery

Characters: **572 / 1000**. Type: complete turning attack.

```text
Create one continuous turning sword sweep for a right-handed fighter. Load the hips and gather the sword outside the right side with the knees soft. Pivot through the feet and carry one broad horizontal sweep around the body while turning exactly once about the vertical axis. Keep the blade outside the torso and the free arm tucked. Plant a stabilizing foot and decelerate the rotation without losing balance. Finish facing the original opponent and gather the sword into guard. One attacking sweep, not continuous spinning. No jump, weapon-hand swap or second flourish.
```

### 25. Absorb a Block and Deliver a Heavy Countercut

Characters: **560 / 1000**. Type: complete defensive counter.

```text
Create one continuous defensive sword counter with both hands on one handle, left below right. Raise a compact diagonal sword guard in front of the upper body. Absorb one imagined frontal strike through bent elbows, shoulders and knees. Keep both feet grounded. Push the guard outward and load the hips for a descending attack, without returning to idle. Release one strong descending diagonal countercut, driven by the legs and torso. Control the low follow-through and recover into guard. No shield appearing, full-body spin, repeated recoil or extra attack.
```

### 26. Complete Forward Combat Roll

Characters: **529 / 1000**. Type: complete dodge.

```text
Create one continuous forward shoulder roll for a right-handed sword fighter. Drop the hips and tuck the chin, keeping the blade outside the body. Roll once diagonally across a shoulder and the upper back, without loading the neck or rolling over the weapon. Bring both feet under the hips and push out of the recovery crouch. Settle immediately into low combat guard facing the original threat. No extra counterattack, second roll, high somersault or long pose hold. The movement is compact and ready to chain into player input.
```

### 27. Complete Backward Combat Roll

Characters: **497 / 1000**. Type: complete dodge.

```text
Create one continuous backward shoulder roll for a right-handed sword fighter. Lower the hips backward with the chin tucked and the sword kept safely outside the rolling silhouette. Roll backward once over the upper back and shoulder, using the free hand to guide balance rather than loading the neck. Gather the feet beneath the body and rise from a compact crouch. Return into low guard aimed at the original opponent. No dramatic backflip, second roll, sword strike or turn away after recovery.
```

### 28. Complete Left Combat Roll

Characters: **473 / 1000**. Type: complete left dodge.

```text
Create one continuous dodge toward the character's LEFT for a right-handed sword fighter. Push from the right foot and tuck into a low leftward roll preparation. Pass once over the left shoulder and upper back, keeping the right-hand blade safely outside the rolling path. Catch the weight on both feet and reorient the chest toward the original opponent. Rise into a ready low guard. No cartwheel, high sideways flip, mirrored weapon hand, second roll or automatic attack.
```

### 29. Complete Right Combat Roll

Characters: **546 / 1000**. Type: complete right dodge.

```text
Create one continuous dodge toward the character's RIGHT for a right-handed sword fighter. Push from the left foot and lower the hips into a compact rightward roll preparation. Roll once diagonally across the shoulder and upper back. Keep the sword extended safely outside the right shoulder's contact path and away from the torso. Gather the feet beneath the hips and turn attention toward the original opponent. Recover into low guard without delay. No cartwheel, weapon-hand swap, repeated roll, extra attack or blade passing beneath the body.
```

### 30. Left Quickstep and Guard Recovery

Characters: **471 / 1000**. Type: complete short evasion.

```text
Create one continuous left quickstep for a right-handed sword fighter. Lower the hips and load the right foot, keeping the sword in compact guard. Push sharply toward the character's left, leading with the left foot while the chest stays aimed at the opponent. Catch the weight and bring the right foot along without crossing the legs. Settle into ready guard with a steady head. No roll, jump, extra step, full turn or sword attack. Keep the motion short and economical.
```

### 31. Right Quickstep and Guard Recovery

Characters: **469 / 1000**. Type: complete short evasion.

```text
Create one continuous right quickstep for a right-handed sword fighter. Load the left foot with a small hip drop and protected free hand. Push sharply toward the character's right, leading with the right foot while keeping the chest toward the opponent. Catch the weight and bring the left foot along without crossing the legs. Settle back into stable sword guard. No roll, high hop, full turn, extra travel step or automatic attack. Keep the right-hand grip unchanged.
```

### 32. Backstep and Immediate Ready Recovery

Characters: **473 / 1000**. Type: complete short retreat.

```text
Create one continuous backstep for a right-handed sword fighter facing an opponent. Compress the front leg slightly while keeping the sword near guard. Push into one short backward evasive step, letting the rear foot lead without turning away. Catch the hips between both feet, bring the front foot into balance and keep the head focused ahead. Settle into low ready guard. No long leap, roll, extra attack or idle collapse. The retreat is compact and immediately reusable.
```

### 33. Fast Sprint Jump, Landing and Running Exit

Characters: **775 / 1000**. Type: complete momentum-preserving jump.

```text
Create one continuous fast forward jump for a right-handed sword fighter. Sprint with a strong forward lean, quick foot contacts and the sword held safely outside the right hip. Plant one foot forcefully, drive the opposite knee and extend through the takeoff ankle. Do not pause in a deep crouch. Travel through an athletic forward flight pose, one knee leading and the other leg trailing. Keep the chest inclined into the momentum and avoid a floaty upright apex. Land once on a bent leading leg, compress briefly and let the other leg swing through. Convert the landing directly into the first two running strides, with no stationary idle recovery. No flip, midair running cycle, sword attack or extra jump. End at a running contact pose that can join the normal run loop.
```

### 34. Standing Jump and Soft Landing

Characters: **597 / 1000**. Type: complete standing jump.

```text
Create one continuous standing combat jump for a right-handed sword fighter. Bend the knees briefly and lower the hips from ready guard, keeping the sword outside the right leg. Push through both feet and extend the ankles, knees and hips into a responsive upward takeoff. Gather the knees modestly during the rise, pass through a stable apex and begin preparing the feet beneath the hips. Land once with slightly staggered feet and absorb through soft ankles and knees. Recover directly into balanced combat guard. No long anticipation, flip, exaggerated superhero pose, second landing or attack.
```

### 35. High-Fall Heavy Landing and Recovery

Characters: **658 / 1000**. Type: complete landing; begins airborne.

```text
Create one continuous heavy landing for a right-handed sword fighter already descending from a high fall. Prepare for impact by gathering the feet beneath the hips, bending the knees and keeping the sword safely outside the right side. Contact the ground once with staggered feet. Compress deeply through the knees and hips while the torso folds forward; the free left hand briefly braces the ground if needed. Remain in a visibly loaded low crouch long enough to show the landing weight, without bouncing. Push through the legs and rise deliberately into a stable ready stance. No initial jump, second impact, forced backward fall or automatic sword strike.
```

### 36. Falling Loop

Characters: **574 / 1000**. Type: independent airborne loop.

```text
Create a looping falling pose for a right-handed sword fighter, already airborne throughout. Hold the knees softly bent beneath the hips, chest slightly forward and eyes tracking the ground. Keep the blade outside the right leg and use the free hand for small balance corrections. Continue subtle shoulder and leg adjustments and return smoothly to the opening pose for a seamless cycle. The game supplies downward travel. No ground contact, takeoff, landing, repeated somersaults, swimming gestures or dramatic flailing. Keep the loop useful for falls of variable duration.
```

### 37. Midair Side Evasion and Fall Recovery

Characters: **606 / 1000**. Type: complete aerial evasion; remains airborne.

```text
Create one continuous airborne evasion for a right-handed sword fighter. Begin already in a controlled falling posture and compress both knees, gathering the sword close to the right ribs. Snap the torso and hips toward the character's left as if making a short lateral air burst. The free forearm counterbalances across the chest and the legs remain compact. Extend one leg slightly and square the shoulders to stabilize the body. Return to a controlled fall-ready pose without floor contact. No takeoff, landing, full spin, sword attack or winglike arm motion. The game supplies the lateral displacement.
```

### 38. High-Cliff Catch, Pull-Up and Stand

Characters: **868 / 1000**. Type: complete high-cliff climb. Weapon stowed.

```text
With the weapon stowed and both hands free, begin falling close to a high cliff, facing the rock with the waist below a reachable rim. Hook both hands over the edge and absorb the falling weight through the shoulders and bent elbows. Brace the boots against the wall, keep the chest close and pull upward with sustained effort through the back and supporting legs. Shift a forearm and then its palm over the lip, lift the LEFT knee onto the top and press through the hands and leg. Move the hips above the rim and bring the RIGHT leg over, establishing both feet on the upper surface. Pass through a stable crouch and stand, releasing the hands only after the legs carry the weight. Show a heavier effort than a small rock mantle. Keep contacts sequential; no jump directly to standing, sliding grips, hand teleport, body passing through the cliff or automatic attack.
```

### 39. Floating-Rock Catch, Left Foot, Right Foot and Stand

Characters: **827 / 1000**. Type: complete floating-rock mantle. Weapon stowed.

```text
Create one continuous rock-edge mantle with both hands free. Begin airborne close to a floating rock, facing its edge, with the waist below the rim and both hands within reach. Hook both hands over the top edge and catch the body, bending the elbows and drawing the chest toward the rock. Raise the LEFT knee first and place the left boot securely on the top surface. Keep both hands supporting the weight. Push through the palms and left leg, lift the hips above the rim and bring the RIGHT foot onto the rock. Shift the center of mass above both feet and settle into a stable low crouch. Stand upright, releasing the hands naturally once balance is secure. Do not move both feet at once, jump from the hanging pose, slide hands along the edge or pass the legs through the rock. Keep the left-foot-then-right-foot order clear.
```

### 40. Low Stone Vault and Ready Exit

Characters: **618 / 1000**. Type: complete intentional vault. Weapon stowed.

```text
Create one continuous vault over a low waist-high stone obstacle, with both hands free. Approach with one deliberate step and lower the hips slightly while looking toward the destination. Place the left palm on the top and raise the right knee to clear the obstacle, pushing from the grounded left leg. Transfer weight across the obstacle, bring the trailing leg through and keep the torso balanced above the support. Land on the far side with bent knees and release the support hand. Recover into a ready standing stance. This is a low step-vault, not a hanging pull-up, high flip or automatic jump from a cliff edge.
```

### 41. Secure Ledge Hang Loop

Characters: **560 / 1000**. Type: independent contact hold. Weapon stowed.

```text
Create a looping ledge hang with both hands fixed shoulder-width apart on a rock rim. The waist remains below the edge and the boots brace the wall. Show restrained breathing and a small weight adjustment through softly bent elbows, keeping the chest near the rock and both hands anchored. Settle the shoulders and hips smoothly back to the opening hanging pose for a continuous loop. No mantle attempt, sideways travel, release of both hands, repeated reaching or weapon handling. This is a stable hold that can last until the player chooses to climb or drop.
```

### 42. Left Ledge Shimmy Loop

Characters: **601 / 1000**. Type: independent lateral traversal cycle. Weapon stowed.

```text
Create one repeatable leftward ledge-shimmy cycle. Begin hanging with both hands on the rim, waist below the edge and boots braced against the wall. Reach the LEFT hand farther left along the rim while the right hand supports the body. Shift the hips and chest beneath the new left grip, sliding the boots along the wall. Bring the right hand along without crossing the arms or releasing both grips at once. Settle into the same relative hanging pose at the new position, ready to repeat. No mantle, jump, turn away from the rock or weapon motion. Align actual travel and contacts to the game surface.
```

### 43. Right Ledge Shimmy Loop

Characters: **585 / 1000**. Type: independent lateral traversal cycle. Weapon stowed.

```text
Create one repeatable rightward ledge-shimmy cycle. Begin hanging by both hands with the waist below a rock rim and the boots supported against the wall. Reach the RIGHT hand farther right while the left hand supports the body. Shift the chest and hips beneath that grip, using the boots for small supporting adjustments. Bring the left hand along without crossing the arms or losing both grips. Settle into the same relative hanging pose at the new position for the next cycle. No mantle, jump, weapon gesture or turn away from the wall. Maintain reachable stable contacts throughout.
```

### 44. Wall-Climb Start, Alternating Ascent and Top-Out

Characters: **838 / 1000**. Type: complete short-wall climb. Weapon stowed.

```text
With the weapon stowed, face a short rough wall and place the left hand on a higher hold and the right on a lower support. Raise the right boot onto a foothold and bring the chest close. Climb with alternating hands and feet: reach one hand while the other hand and both boots support the body, press through a leg to raise the hips, then transfer support before reaching again. Keep three contacts during each weight shift. At the upper lip, secure both hands over the rim while one boot presses the wall. Pull the chest above the edge, place the LEFT knee on top and push through both palms. Move the hips over the ledge, bring the RIGHT leg onto the surface, settle into a crouch and stand balanced. Connect the ascent and top-out without an idle reset, running up a smooth wall, floating between holds or leaping directly to standing.
```

### 45. Deliberate Wall Push-Off into Controlled Fall

Characters: **647 / 1000**. Type: complete wall release. Weapon stowed.

```text
Create one continuous wall push-off for a climber with both hands and boots initially supported against a rock wall. Look toward the intended escape direction and compress both knees toward the chest while maintaining hand contact. Release the hands and push forcefully away through both boots, extending the ankles and knees. Let the head and shoulders guide a controlled turn toward the new travel direction while the legs gather underneath the pelvis. Stabilize into a reusable falling posture, arms balancing and knees soft. End airborne without landing. No backward somersault, repeated wall run, additional jump or sudden return to the wall.
```

### 46. Failed Ledge Catch, Slip and Fall

Characters: **613 / 1000**. Type: complete failed traversal. Weapon stowed.

```text
Create one continuous failed ledge catch. Begin falling close to a rock face with both hands within reach and the waist below the rim. Reach both hands over the edge, but establish only one secure grip. Let one shoulder drop and the torso swing under the supporting hand. Make one urgent reach with the free hand while the boots search for support. The remaining grip slips; release the edge and let the body move away from the wall. Regain an upright falling posture with the arms balancing and the knees softly bent. End airborne. No successful mantle, repeated reach attempts, upward teleport or ground impact.
```

### 47. Alert Sword Combat Idle

Characters: **510 / 1000**. Type: independent idle loop.

```text
Create a looping combat idle for a right-handed sword fighter. Keep the left foot slightly forward, knees soft, sword near the right hip and the free left hand protecting the torso. Take a subtle controlled breath and shift a small amount of weight between planted feet without changing heading. Keep the gaze fixed ahead. Let the chest and shoulders settle naturally back into the opening pose for a seamless loop. Remain alert and balanced. No foot travel, weapon flourish, attack, turn or casual relaxation.
```

### 48. Exhausted Combat Idle

Characters: **483 / 1000**. Type: independent fatigue loop.

```text
Create a looping exhausted stance for a right-handed sword fighter who is still trying to remain in combat. Let the shoulders sag, the chest breathe heavily and the knees flex slightly under fatigue. Keep the sword low outside the right leg and the free hand near the abdomen. Recover a little tension and return smoothly to the opening tired pose without fully relaxing. Keep both feet planted and attention forward. No collapse, repeated injury gesture, attack or death transition.
```

### 49. Guarded Forward Walk Loop

Characters: **615 / 1000**. Type: independent in-place locomotion loop.

```text
Create one repeating forward combat-walk cycle for a right-handed sword fighter, maintaining a steady weapon guard and forward gaze. Lead with the left foot and transfer weight carefully through bent knees while the right foot advances to support. Keep the sword near the right hip and the free hand protected. Complete the opposite weight transfer and return to the matching gait phase without stopping. Use measured grounded steps without crossing the feet or excessive vertical bounce. No attack, heading change, running burst or idle ending. Keep overall horizontal root position fixed for engine-driven travel.
```

### 50. Guarded Left Strafe Loop

Characters: **520 / 1000**. Type: independent in-place lateral locomotion loop.

```text
Create one repeating left strafe cycle for a right-handed sword fighter, keeping the chest and eyes aimed toward an opponent in front. Lead with the left foot, shift the hips laterally and bring the right foot along without crossing the legs. Keep the knees low and weapon guard stable. Continue the lateral rhythm and return to a matching gait phase for a clean loop. Do not turn into ordinary forward walking, pause, swing the sword or hop. Keep the overall root position fixed so the game can control sideways travel.
```

### 51. Guarded Right Strafe Loop

Characters: **517 / 1000**. Type: independent in-place lateral locomotion loop.

```text
Create one repeating right strafe cycle for a right-handed sword fighter who keeps the chest facing an opponent ahead. Lead with the right foot, catch the lateral weight shift and bring the left foot along without crossing the legs. Keep the sword steady and the head level. Continue the same low stepping rhythm and return to the matching gait phase for looping. No body turn into forward walking, added sword attack, high bounce or idle pause. Keep the overall root position fixed for engine-driven sideways motion.
```

### 52. Guarded Backward Walk Loop

Characters: **521 / 1000**. Type: independent in-place backward locomotion loop.

```text
Create one repeating backward combat-walk cycle for a right-handed sword fighter looking toward the opponent in front. Move the rear foot back first, transfer weight carefully and let the front foot follow without crossing. Keep the knees soft and the sword ready outside the right side. Continue the alternating backward stepping pattern and return to the matching gait phase. No turn away, backward sprint, attack, trip or stop. Keep the overall horizontal root fixed so the engine supplies the actual retreat distance.
```

### 53. Forward Run Loop

Characters: **579 / 1000**. Type: independent in-place run cycle.

```text
Create a seamless forward run loop for a right-handed sword fighter. Alternate clear planted contacts and short flight phases with a slight forward body lean. Hold the sword safely outside the right hip with the blade trailing, while the free left arm provides a compact counter-swing. Continue at the same steady pace and return to the opening running phase with matching foot and hip motion. Keep the head stable and heading unchanged. No attack, leap, drawing gesture, sprint acceleration or idle stop. Keep overall horizontal root travel in place for the movement controller.
```

### 54. Maximum-Speed Sprint Loop

Characters: **574 / 1000**. Type: independent in-place sprint cycle.

```text
Create a seamless maximum-speed sprint loop for a right-handed sword fighter. Use a pronounced forward lean, forceful knee drive, long rear-leg extension and very quick ground contacts. Hold the sword low and safely outside the right leg while the free arm counterbalances strongly. Sustain the same athletic speed and return to the matching opening stride phase without decelerating. Keep the gaze ahead and the torso controlled. No exaggerated bounding, sword strike, heading change or idle ending. Keep overall horizontal root travel in place for engine-controlled speed.
```

### 55. Sprint Brake, 180-Degree Pivot and Guard

Characters: **607 / 1000**. Type: complete stop-and-turn transition.

```text
Create one continuous stop-and-turn for a right-handed sword fighter. Begin running fast, then plant one foot ahead of the hips and bend the knee to brake. Let the trailing foot catch the remaining momentum. Lower the hips and steady the sword outside the right side while the head looks toward a threat behind. Pivot through the planted feet to turn exactly one hundred eighty degrees, with the hips leading the shoulders and the blade kept clear of the torso. Reposition the feet into a staggered guard facing the new direction. No extra spin, jump, sword attack or idle reset between braking and turning.
```

### 56. Raise Guard, Absorb a Block and Lower to Ready

Characters: **608 / 1000**. Type: complete defensive action.

```text
Create one continuous sword block for a right-handed fighter. The left hand joins below the right on one handle. Raise the blade diagonally in front of the upper body and lower the hips slightly. Maintain a firm guard with bent elbows, shoulders down and eyes able to see past the weapon. Absorb one imagined frontal strike. Let the elbows and sword recoil slightly toward the chest while the knees and hips resist the force. Stabilize the guard without dropping the blade or moving the feet wildly. Lower smoothly into ready stance. No counterattack, shield appearing, repeated hit recoil or full-body spin.
```

### 57. Precise Parry into Riposte

Characters: **710 / 1000**. Type: complete defensive finisher; attacker only.

```text
Create one continuous parry and riposte for a right-handed sword fighter facing an imagined opponent. Gather into a compact ready guard with the knees loaded. Deflect one imagined incoming strike with a short outward sword parry, keeping the elbow close and the torso balanced. Chamber the blade near the right ribs and place the left hand below the right on the handle. Shift weight into the rear leg without pausing in idle. Drive one decisive straight thrust at torso height using the legs and hips. Hold the committed extension briefly while maintaining balance. Withdraw along the same line and return into guard. Animate only this fighter. No visible enemy, gore, repeated thrusts or wide spinning parry.
```

### 58. Guard Break, Stagger and Recovery

Characters: **601 / 1000**. Type: complete defensive failure.

```text
Create one continuous guard-break reaction for a sword fighter holding a two-handed defensive guard. Brace behind the blade with bent knees and elbows. A heavy imagined frontal blow overwhelms the guard. Push the weapon and arms outward, open the chest and force the hips backward. Take one small catching step, let the shoulders slump and expose the torso in a clearly staggered posture. Keep the sword held securely. Regain balance through the legs and slowly gather the arms back toward the body. Recover into guarded readiness. No counterattack, full fall, repeated impact or sudden instant reset.
```

### 59. Frontal Hit and Responsive Recovery

Characters: **597 / 1000**. Type: complete light hit reaction.

```text
Create one continuous frontal hit reaction for a right-handed sword fighter. Begin in alert ready guard with both feet supporting the body. React to one quick torso hit by contracting the abdomen, drawing a shoulder inward and flexing the knees. The head follows the chest with a slight delay. Catch the weight without falling or launching backward. Keep the right-hand sword safely outside the legs and the free hand briefly near the impact area. Return directly into combat guard. No repeated flinch, prolonged stun, counterattack or dramatic collapse. Keep the action compact and interruptible.
```

### 60. Upward Launch, Knockdown and Get-Up

Characters: **883 / 1000**. Type: complete reaction reference; the game controls actual impact and flight timing.

```text
Create one continuous involuntary knockdown and recovery for a right-handed sword fighter. An imagined hit from below launches the body upward. Let the pelvis rise first, torso arch briefly and arms and legs lag behind. Do not add a voluntary crouch-and-jump preparation. Lose the arch and transition into an unstable falling posture, keeping the sword outside the right side. Contact the ground on the back and shoulder with a protective chin tuck. Keep the blade away from the torso and do not bounce. Settle on the ground briefly, showing the weight of the knockdown. Roll onto one hip, plant the free left palm and bring one knee beneath the hips. Push through the grounded hand and planted foot to rise from a low crouch. Recover into combat guard without attacking. One launch, one impact and one get-up. No repeated fall, acrobatic dodge roll or levitating return to standing.
```

### 61. Healing Flask Use and Return to Guard

Characters: **632 / 1000**. Type: complete utility action.

```text
Create one continuous healing-item use for a right-handed sword fighter. The right hand keeps the sword lowered safely outside the body; the left hand uses an imagined small flask. Reach the left hand to the belt while maintaining a cautious grounded stance. Bring the flask grip toward the mouth and tilt the head slightly. Take one quick deliberate drink with a small wrist tilt and restrained chest movement. Lower the left hand back toward the belt. Return to guarded readiness, eyes focused ahead. No repeated drinking, extra flourish, celebratory gesture or visible magical effect. A separate flask prop can be attached later.
```

### 62. Fatal Collapse and Motionless Finish

Characters: **671 / 1000**. Type: complete death action.

```text
Create one continuous fatal collapse for a right-handed sword fighter. React to a final injury with a small torso contraction and sudden loss of tension through the legs. Let the knees buckle and the torso fold forward. The free left hand reaches instinctively toward the ground while the sword remains outside the right side. Collapse onto a forearm and side, letting the hips and shoulder settle in sequence without landing on the blade. Allow one small residual settling motion as the body loses all support. Remain motionless in the final pose. The fall is heavy and irreversible, not a deliberate kneel. No get-up, repeated twitching, disappearance or reset to idle.
```

### 63. Draw Sword and Enter Combat Guard

Characters: **582 / 1000**. Type: complete weapon-ready transition.

```text
Create one continuous sword draw for a right-handed fighter with the scabbard at the left hip. Shift into a staggered stance. The left hand steadies the scabbard while the right hand crosses the abdomen and grips the handle. Pull the blade clear along one continuous axis, turning the hips slightly to create clearance from the torso. Bring the blade safely toward the right-side guard, with the free left hand returning to protect the chest. Settle into alert combat readiness. No attacking draw cut, extra flourish, blade passing through the body or immediate automatic sheathing.
```

### 64. Finish Combat, Sheathe and Relax

Characters: **676 / 1000**. Type: complete weapon-stow transition.

```text
Create one continuous sword sheathing action for a right-handed fighter with the scabbard at the left hip. Let the combat tension ease and bring the blade in front of the body at a safe angle. The left hand finds and steadies the scabbard mouth while the right hand aligns the blade along the insertion axis. Guide the blade into the scabbard smoothly, keeping the wrist natural and the weapon clear of the abdomen. Close the final distance with one small decisive motion and rest the right hand near the handle. Release the shoulders with one settling breath and finish standing relaxed but alert. No additional slash, body spin, duplicate sheathing gesture or victory dance.
```

## Practical generation order

Start with 01, 02, 03, 04, 05, 06, 07, 14, 16, 17, 26, 33, 38 and 39. The older 128-clip document is a pose-detail reference, not a list of required separate generation jobs. Add meaningful gameplay markers later without generating every small movement separately.

Skill 4 contains a proposed visible descent/landing; the current prototype returns immediately after its cross-cut. Keep or trim that ending according to the agreed integration. No gameplay code is changed by this document.
