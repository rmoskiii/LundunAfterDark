# iPhone test checklist

Phone: ____  iOS: ____  Build date: ____  Commit: ____

Mark each line: [x] pass, [F] fail, [-] skipped.
For a fail, note the ID, what you saw, and a screenshot.

## Setup (on the Mac)

1. Free up disk space. About 8 GB was free when this was written, which may not be enough. Aim for 20 GB (a cautious guess, not a measured need).
2. Open the project in Unity 6000.6.4f1. In the Project window, double-click Assets/Scenes/Lundun.
3. Click File → Build Profiles, then click iOS on the left. If you see "Switch Profile", click it and wait.
4. Tick "Development Build". This adds the test-only mission picker. It is left out of normal builds, so players never see it.
5. Click Build and choose the builds/iOS folder. If Unity asks, choose Replace: the old export is out of date.
6. If the build stops and mentions RadioManifest, click Lundun → Radio → Rebuild Manifest, then build again.
7. In the Console, look for "Info.plist: added NSPhotoLibraryAddUsageDescription". If it is missing, skip A6 and A7.
8. Plug in the iPhone, unlock it and tap Trust. If Xcode asks for Developer Mode, turn it on in iPhone Settings → Privacy & Security.
9. Double-click builds/iOS/Unity-iPhone.xcodeproj. Choose your iPhone at the top of Xcode.
10. If Xcode shows a signing error: click Unity-iPhone on the left → Signing & Capabilities → tick "Automatically manage signing" → choose your team.
11. Click the Run triangle. If the iPhone says the developer isn't trusted: Settings → General → VPN & Device Management → trust it.
12. When the game opens, click Stop in Xcode. Open the game from its icon for all tests.

WARNING: this test wipes the story save on the phone. Stop here if you want to keep it.

## Skip to any mission (test builds only)

Pause → MISSIONS → tap a mission under "TEST: SKIP TO ANY MISSION". It starts straight away beside the person who gives it.

- It quits the mission you're on and marks earlier story missions as done. It changes your save.
- Choices you haven't made are filled in: M05 pay, M07 fight, M08 let him go, M11 service gate.
- For harder missions: Pause → CONTROLS → LOADOUT → TEST gives every weapon.
- If you don't see it, "Development Build" wasn't ticked.

## Part A: systems, riskiest first

- [ ] A1 Launch. Watch the title for a minute → four city shots fade in turn, with no freeze or crash. (New; loads the whole city)
- [ ] A2 New game. Tap START GAME, pick a character, tap START → the opening scene plays, then the buttons come back beside Kemi. If you see CONTINUE instead, tap it, then Pause → NEW GAME. (New; the city loads twice)
- [ ] A3 Skip. After about a minute tap SKIP TUTORIAL → money goes up, you can move, and Tayo's marker appears. (New mission flow)
- [ ] A4 Speed. (A test build runs a little slower than the real one, so repeat this with Development Build unticked before release.) Pause → DISPLAY → PERFORMANCE → SHOW. Go to Knightsbury. Tap +1h by the clock until 23:00, and the weather button until HEAVY. Drive for 5 minutes → fps stays near 30. Write down fps, res, gpu and cpu. (Heaviest area plus night and rain)
- [ ] A5 Memory. Play 20 minutes without closing the game, visiting Brixtun and Kingsmere → it never drops to the Home Screen. Note if the phone gets hot. (Large city in memory)
- [ ] A6 Share. Get 2 stars and escape, then Pause → SHARE → Save Image → the picture is in Photos and the game carries on. (Not in the old export; needs photo permission)
- [ ] A7 Clip. Pause → DISPLAY → CLIPS → ON and allow it. Play 20 seconds, pause, SAVE CLIP → Save Video → it plays in Photos with sound. (Not in the old export)
- [ ] A8 Interruptions. With the car radio on: take a call, unplug or disconnect headphones, then go Home and back → sound recovers each time. After Home, the PAUSED menu is showing. (Not in the old export)
- [ ] A9 Save. Note your money, swipe the game away, reopen, tap CONTINUE → money, guns and finished missions are the same. (Losing progress is serious)
- [ ] A10 Screen fit. Try every button on foot and driving, then UI SIZE → LARGE → nothing is under the notch, overlapping or stuck. (Touch only shows its faults on a phone)
- [ ] A11 Tube. Tap TAKE THE TUBE and ride, then try SKIP, then walk down the steps yourself → you come up at the right station each time. (Often changed)
- [ ] A12 Police. Get 3 stars and lose them. Then get BUSTED once and WASTED once → you come back in control each time, with no stars. (Recently tuned)
- [ ] A13 Scooter and bike. Ride a hire scooter into a wall, then ride a hire bike → you fall off the scooter, get up, and can ride again. (Recent work)
- [ ] A14 Driving and guns. Try each STEERING option, steal a car, then aim, fire and reload → everything responds and the camera follows. (Used in most missions)
- [ ] A15 Fuel station. Shoot a TOPUP pump from a distance → it catches fire, then explodes; no long freeze. (Many effects at once)
- [ ] A16 Radio, map and shops. Change station, set a map waypoint, go into a shop and out → station changes, route shows, you don't get stuck. (Less recent)
- [ ] A17 Start again. Pause → NEW GAME → START AGAIN → pick a character → START → money is £200 and M01 begins. (Wipes the Part A save)

## Part B: missions, in unlock order

Short on time? Use the picker and follow the retest order at the bottom instead. Play it through in order at least once before release, because skipping misses the hand-over from one mission to the next.

Leave difficulty on NORMAL. Choices run on a timer, so pick promptly.
This route covers the most: M05 PAY, M07 FIGHT, M08 LET HIM GO, M11 SERVICE GATE, M12 PAPERS.

A mission passes when MISSION PASSED shows, the money goes up, and you can move.

**Sitting 1**

- [ ] M01 One Last Favour (risk 9). Starts by itself. → Kemi rides with you, you can catch the parcel thief, and the parcel can be picked up. Watch: the opening scene and the chase on foot.
- [ ] M02 Easy Money (risk 13). Tayo, at FADEZ BARBERS. → The till robbery counts up, police arrive, and the car swap works. Watch: holding the rob button.
- [ ] B1 Quit. During M02: Pause → QUIT MISSION → you're free. Step well away, walk back in → it starts again. Then finish M02.
- [ ] M03 No Way Home (risk 8). Follows M02 by itself. → You can board the train on foot while wanted and get off at Rye Lane. Watch: boarding and leaving the train.
- [ ] M13 Kemi's Deliveries (risk 15). Kemi, at the bike dock near LAGOS FOODS. → The timer runs and three drops count. Watch: the marker moving to each new drop.
- [ ] M04 Estate Business (risk 12). Marcus, at James's front door. → Kingsley speaks from the balcony, then the fight starts and can be finished. Watch: Marcus staying with you.
- [ ] B2 Retry. Get WASTED in the M04 estate fight → MISSION FAILED shows. RETRY puts you back at the balcony scene with full health and normal speed.
- [ ] M05 Uncle's Rules (risk 11). Uncle Femi, inside LAGOS FOODS. Choose PAY £1,000. → £1,000 goes, Hollis shows his phone, and the gunmen arrive. Watch: the choice buttons and the closing captions.
- [ ] M14 Prove Yourself (risk 14). Marcus, at Gilmore Green. → All five timed trials run in turn. Two or more in time unlocks CALL MARCUS. Watch: getting into Marcus's car.

**Sitting 2**

- [ ] M06 Passenger Problems (risk 7). Marcus, at Knightsbury Circus. → Three cars chase, then a motorbike, and the chase ends. Watch: speed, and cars that never count as lost.
- [ ] M07 Home Turf (risk 10). Marcus, at James's front door. Choose FIGHT. → The market fight starts and everyone can be beaten. Watch: slow motion ending after the choice.
- [ ] B3 Home during a choice. At the M08 choice, go Home and come straight back → you can still choose, or it has chosen for you. Buttons and speed return to normal.
- [ ] M08 Blood Is Thicker (risk 4). Follows M07 by itself. Choose LET HIM GO. → You can follow Tayo by bike, ride the Tube after him, and catch him. Watch: Tayo getting stuck, and the Tube exit.
- [ ] M09 Paper Trail (risk 5). Uncle Femi, at James's front door. → You can find the fence gap, take the ledger and get out, seen or not. Watch: torches and the "looking" meter.
- [ ] M10 Open For Business (risk 6). Follows M09 by itself. → The van loads at three shops, unloads, then the shop fight starts. On NORMAL, wrecking the van sends you back to the start.
- [ ] B4 Followed in M10. Let the grey car follow you to the shop → seven men come and the camera label says "7 SUBJECTS". (Label just fixed)
- [ ] M15 Warehouse 9 (risk 3). Tayo, by Warehouse Lane, Canary Quay. Do it before M11. → You get in and out of the warehouse, then fly and land on the green pad. Watch: falling through the floor, and the UP and DOWN buttons.

**Sitting 3**

- [ ] M11 Family Meeting (risk 2). Uncle Femi, at James's front door. Choose THE SERVICE GATE. → You ride the Wheel, find three weak points with the binoculars, choose, and ride down. Watch: getting stuck on the Wheel, and the view after the binoculars.
- [ ] M12 Lundun After Dark (risk 1). Follows M11 by itself. Choose GIVE IT TO THE PAPERS. → You get the ledger, escape through the gardens, fly from the roof, and see the ending. Watch: moving in and out of the palace, and 5-star slowdown.
- [ ] B5 M12 ending. After choosing the papers → the final card says Hollis is in a cell, not that he answers to James. (Text just fixed)
- [ ] B6 After the end. Swipe the game away, reopen, CONTINUE, open Pause → MISSIONS → all 15 missions are listed.

## If something breaks

- Stuck: screenshot, then Pause → QUIT MISSION. Note the last instruction on screen.
- Game closed by itself: note the time. In Xcode: Window → Devices and Simulators → your iPhone → View Device Logs.
- Slow: turn on PERFORMANCE and photograph the numbers.
- Stop and report first if the game crashes, loses a save, or a mission can't be finished.

Retest order: M12, M11, M15, M08, M09, M10, M06, M03, M01, M07, M05, M04, M02, M14, M13.
