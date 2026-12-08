# Stadium crowd reactions

Prototype after Player v Computer supports a complete match with coherent computer turns. Begin with one lower stadium section beside the north end of the halfway line. Judge the reaction from the usual match camera before expanding to both tiers.

## Prototype

Lower-tier section 04, immediately east of the north halfway aisle, has GPU pose data for planted standing, independent arm raises, and a shallow hop. Open Room in Edit Mode and use **CounterAttack > Room > Crowd Prototype** to compare poses. Select **Seated** to reset the preview. The bake checks the section's seated vertices and outfit assignments against the authored mesh before writing the pose data.

The **Ambient Animation** preview runs the same GPU motion used during matches in this section. Small groups rise, wave, and settle over 3–5 seconds, staggered across rotating 40-second cycles. Lower section 04 follows its assigned team for goals and score-based reactions. The prototype menu also previews **Goal Cheer**, **Shot Disappointment**, **Leading Supporters**, and **Foul Anger**. The disappointment preview repeats every five seconds so the full sequence can be inspected. The fixed poses remain available for inspection.

## Match behavior

| When | Scoring or leading supporters | Other supporters |
| --- | --- | --- |
| Goal celebration and players returning to position | Aim for 97% standing. Mix fast left-arm, right-arm, and both-arm cheers and scattered full-body jumps throughout the cheer. Give each jumper an individual takeoff time and a standing beat after landing. | Continue ordinary crowd activity. |
| Off-target shot or goalkeeper save | The shooting team's supporters rise and lift both arms, then bring their hands to their heads together before sitting at staggered times. | Continue ordinary or leading-team activity. |
| Confirmed foul | About 70% stand and raise one arm. Each supporter holds it up until sitting back down at their own time. | Use the same protest target. Goal reactions take priority. |
| After the players return, while a team leads | Aim for 60% standing and waving intermittently. Keep some of the spectators who were already standing on their feet through the transition. | Return to ordinary activity. |
| Throughout the match | Rotate small groups that stand and lift their arms for 3–5 seconds, aiming for about 10% participating at a time during ordinary play. | Apply the same behavior on both sides. During goal and lead reactions, vary gestures within the active group so the percentages do not stack. |

After an equalizer, ease both sides back to ordinary activity once the celebration and player return finish. Treat the percentages as targets per team's occupied seats across its sections. Preserve recognizable differences between the home and away ends even when their crowd sizes differ.

## Implementation

1. **Author the poses.** Extend [RoomStadiumEditorTools](../../Assets/Editor/RoomStadiumEditorTools.cs) to bake the seat-relative data needed for a planted seated-to-standing transition, independent shoulder and elbow movement, and a shallow body hop. Keep the existing section meshes and spectator outfit IDs. Preview seated, standing, and raised poses on the authored prefab. Check feet, neighboring seats, and row clearance.
2. **Animate the existing section meshes.** Extend [StadiumVertexColor.shader](../../Assets/Materials/StadiumVertexColor.shader) and [StadiumCrowdController](../../Assets/Scripts/GamePlay/StadiumCrowdController.cs). Feed reaction state and start time to each section on transitions and animate vertices on the GPU. Keep the existing outfit palette. Check deformed mesh bounds and visible shadows. Avoid per-spectator GameObjects, Animators, physics, and CPU mesh updates.
3. **Choose spectators in groups.** Use cosmetic randomness keyed by section, spectator ID, and reaction sequence. Mix small groups of neighboring fans with scattered individuals. Give each fan a stable selection through the reaction, with varied rise delay, gesture, cadence, and settling time. Stagger the ambient groups so their 3–5 second reactions overlap naturally and the same seats do not always move.
4. **Use the existing goal lifecycle.** Hook into the presentation lifecycle used by [GoalFlowManager](../../Assets/Scripts/Managers/GoalFlowManager.cs). Use the credited team, including own goals. Keep the goal reaction active through the return and clear it on normal completion, skipped reset, or cleanup. Derive the lead reaction from the current score so loading or reconnecting restores the right baseline. Use the existing team assignments for club and international crowds.
5. **Run locally on each client.** Drive broad reactions from the confirmed match score and goal presentation already available on each client. Individual gestures can differ. Keep cosmetic randomness independent of gameplay dice and send no crowd-specific network messages. Verify the goal and return lifecycle on both host and guest before expanding the feature.

## Verification checklist

- [ ] Prototype one section and check that standing, each arm choice, and the hop read from the normal match camera. Check a close view for clipped limbs and abrupt settling.
- [ ] Check the full crowd for home and away goals, an own goal, an equalizer, a goal that extends a lead, and a goal by a team that still trails. Verify the celebration lasts through the player return and returns to the correct score-based state after cleanup.
- [ ] Confirm the ambient 3–5 second reactions remain staggered and do not inflate the goal or lead targets. Verify existing team outfit colors in club and international matches.
- [ ] Add a dedicated visual feature test folder and checklist for reaction targets and presentation transitions. Compile through the live Unity Editor and run focused coverage. Keep the change presentation-only.
- [ ] Compare CPU and GPU frame times with the effect enabled and disabled in standalone macOS and Windows builds. Use the same camera and settings for ordinary play, the widest view of the stadium, and a goal celebration through the return. Check draw calls, shadow cost, and frame-time spikes on both online clients. Decide whether to expand beyond the prototype after reviewing readability and measured frame cost.
