// Generated from OpenPAL4 game_function_catalog.inc (GPL-3.0-or-later).
using System;
using System.Collections.Generic;

namespace Pal4.Core
{
    public enum ArgType : byte { Int, Bool, Float, Double, String }
    public sealed class GameFunction { public int Id; public string Name; public char Result; public ArgType[] Args; }
    /// Signatures of the 264 services PAL4 registers with its AngelScript 2.2 engine.
    public static class GameFunctions
    {
        public static readonly Dictionary<int, GameFunction> All = Build();
        static Dictionary<int, GameFunction> Build()
        {
            var d = new Dictionary<int, GameFunction>();
            foreach (string line in Data.Split('\n'))
            {
                string[] p = line.Trim().Split(' '); if (p.Length < 3) continue; string a = p.Length > 3 ? p[3] : ""; var args = new ArgType[a.Length];
                for (int i = 0; i < a.Length; i++) args[i] = (ArgType)"ibfds".IndexOf(a[i]);
                int id = int.Parse(p[0]); d.Add(id, new GameFunction { Id = id, Name = p[1], Result = p[2][0], Args = args });
            }
            return d;
        }
        // id name result(v/i/b/f/s) arguments(i/b/f/d/s)
        const string Data = @"
55 giIMMBegin v
56 giIMMEnd v
57 giNewGame v
58 giCameraCtrlYPR v fffb
59 giCameraCtrlDist v fb
60 giCameraCtrlYPRD v ffffb
61 giCameraGetDist f
62 giCameraGetYaw f
63 giCameraGetPitch f
64 giCameraGetRoll f
65 giArenaLoad v sssb
66 giArenaReady v
67 giArenaReadyRestore v
68 giArenaHint v
69 giArenaComeFromHere i ss
70 giPlayerSetLeader v i
71 giPlayerSetVisible v ib
72 giPlayerAttachCollision v i
73 giPlayerDetachCollision v i
74 giPlayerLock v
75 giPlayerUnLock v
76 giSetNpcVisible v sb
77 giNpcCreate v ssfff
78 giNpcDelete v s
79 giSystemExchange v i
80 giMonsterStopPursuit v
81 giCameraSetMode v ib
82 giGetGoodsOpenCondition i i
83 giSetGoodsOpenCondition v ii
84 giNpcPauseBeh v s
85 giNpcResumeBeh v s
86 giOpenWeather v i
87 giCloseWeather v
88 giSetMinimapExpmode v i
89 giGetRandnum i ii
90 giSetTempGameState v i
91 giFlushTailYAngle v
92 giAddCombatMonster v ii
93 giConfigCombatParam v biii
94 giConfigCombatBgm v s
95 giConfigCombatCamera v s
96 giStartCombat v s
97 giSetObjectVisible v sb
98 giAddProperty v iib
99 giDelProperty v iib
100 giPlayerInTeam v ib
101 giPlayerOutTeam v ib
102 giGOMTouch v s
103 giCameraSetCollide v b
104 giCameraSeekToPlayer v
105 giCameraAutoSeek v b
106 giPlayerSetAttr v iii
107 giPlayerGetLeader i
108 giSetPlayerLevel v ii
109 giAddPlayerEquip v ii
110 giOpenMovieFlag v i
111 giAddQuestComplatePercentage v i
112 giAddEquipment v ib
113 giPlayerCurrentSetVisible v b
114 giSetFullHP v
115 giSetFullMP v
116 giGetPlayerLevel i i
117 giGotoLogo v
118 giPlayerUnHoldAct v i
119 giNpcUnHoldAct v s
120 giCameraSetDistOptEnable v b
121 giMonsterSetHide v sb
122 giGameObjectSetResearch v sb
123 giSetPortrait v sb
124 giBGMConfigSetMusic v s
125 giBGMConfigIsInArea b s
126 giScriptMusicMute v b
127 giScriptMusicPlay v siff
128 giScriptMusicStop v if
129 giArenaMusicStop v f
130 giWorldMapSetState v si
131 giGetPuzzleGameResult i
132 giAlwaysJump v b
133 gi2DSoundPlay i si
134 gi2DSoundStop v
135 gi2DSoundStopID v i
136 giCGEffPlay v i
137 giCGEffStop v
138 giEffectPlay v sifff
139 giEffectPlayWithPlayer v sii
140 giEffectPlayWithCurrentPlayer v si
141 giEffectPlayWithNPC v sis
142 giEffectPlayWithOBJ v sis
143 giEffectStopWithOBJ v s
144 giShowHint v sff
145 giPlayerAddSkill v iib
146 giMonsterSetVisible v sb
147 giPlayerRandomPosition v iff
148 giPlayerCurrentRandomPosition v ff
149 giEventVolumeVisible v sb
150 giAllPlayerGarb2 v
151 giPlayerGarb2 v i
152 giAllPlayerGarb1 v
153 giPlayerGarb1 v i
154 giGetVisibleObject b s
155 giGetVisibleMonster b s
156 giCheckPackProperty b ii
157 giGrantSystemUi v ib
158 giOpenSystemUi v i
159 giGrantSmithSystem v bbbb
160 giGrantMagicSystem v bb
161 giCheckMagicMastered b
162 giSelectDialogAddItem v s
163 giSelectDialogGetLastSelect i
164 giGOBAttachToPlayer v ssib
165 giGOBAttachToCurrentPlayer v ssb
166 giGOBDetachFromPlayer v i
167 giGOBDetachFromCurrentPlayer v
168 giEffectAttachToPlayer v isb
169 giEffectAttachToCurrentPlayer v sb
170 giEffectDetachFromPlayer v i
171 giEffectDetachFromCurrentPlayer v
172 giEffectAttachToNpc v ssb
173 giEffectDetachFromNpc v s
174 giGOBAttachToNpc v sssb
175 giGOBDetachFromNPC v s
176 giGOBSetPosition v sfff
177 giScriptClearCTXButCurrent v
178 giAddMoney v ib
179 giPayMoney v ib
180 giHideGASkillObject v
181 giShowSignpost v
182 giPlayerSetEmotion v is
183 giPlayerResetEmotion v i
184 giPlayerCurrentSetEmotion v s
185 giPlayerCurrentResetEmotion v
186 giLINGSHALegsInjured v s
187 giLINGSHALegsHealing v
188 giNpcSetEmotion v ss
189 giNpcResetEmotion v s
190 giGetPropertyNumb i i
191 giPlayerCurrentGetPosX f
192 giPlayerCurrentGetPosY f
193 giPlayerCurrentGetPosZ f
194 giArenaGetName s
195 giArenaGetArea s
196 giArenaSkillEnable v b
197 giShowInnDialog v b
198 giGetInnDialogResult i
199 giPlayerTakeARest v
200 giIsNightTime b
201 giPlayerSetPosRot v iffff
202 giPlayerSetPosRot v sffff
203 giStartUiTimer v is
204 giPlayerForbidenSkill v iib
205 giGetMoney i
206 giSelectDialogSetDefaultSelect v i
207 giShowQuestDialog v s
208 giGetQuestDialogResult i
209 giResetPlayerToJumpStart v
210 giGOBReset v s
211 giCheckEquipInInventory b i
212 giRemoveEquipment v ib
213 giAddPrescription v ib
214 giEnableShadow v b
215 giAddRoundTimes v
216 giTimeScript v fs
217 giTimeScriptTerminate v
218 giConfigCombatGroundCamera v s
219 giAddPlayerFavor v iii
220 giGetPalTestResult i i
221 giSetMinimapLevel v i
222 giPetShow v b
223 giNpcAttachEffect v ssi
224 giNpcDetachEffect v s
225 giMstAttachEffect v ssi
226 giMstDetachEffect v s
227 giPlayerHookEffect v isi
228 giPlayerDetachEffect v i
229 giCommonDialogGetLastSelect i
230 giConfigCombatVipMonster v i
231 giEnableSTS v i
232 giClearUiTimer v
233 giPauseUiTimer v
234 giResumeUiTimer v
235 giSetFullRage v
236 giUiTimerGetSaveData i
237 giScriptMusicPause v
238 giScriptMusicResume v
239 giWait v d
240 giTalk v ss
241 giRandTalkPush v s
242 giRandTalk v
243 giRandTalkRelease v
244 giTalkWait v
245 giPlayerDoAction v isib
246 giPlayerEndAction v i
247 giPlayerCurrentDoAction v sib
248 giPlayerCurrentEndAction v
249 giPlayerSetPos v ifff
250 giPlayerCurrentSetPos v fff
251 giPlayerSetRot v is
252 giPlayerSetAng v if
253 giPlayerCurrentSetAng v f
254 giPlayerFaceToPlayer v iib
255 giPlayerSetDir v ifb
256 giPlayerFaceToNpc v isb
257 giPlayerWalkTo v ifffb
258 giPlayerRunTo v ifffb
259 giPlayerCurrentWalkTo v fffb
260 giPlayerBackTo v ifffb
261 giPlayerBlendOut v ifb
262 giPlayerBlendIn v ifb
263 giPlayerFaceToCurrentPlayer v ib
264 giCurrentPlayerFaceToNpc v sb
265 giPlayerDoActionRepeat v is
266 giPlayerEndActionRepeat v i
267 giPlayerEndMove v i
268 giCurrentPlayerEndMove v
269 giNpcWalkTo v sfffb
270 giNpcRunTo v sfffb
271 giNpcBackTo v sfffb
272 giNpcDoAction v ssib
273 giNpcEndAction v sb
274 giNpcSetPos v sfff
275 giNpcSetRot v ss
276 giNpcSetDir v sfb
277 giNpcFaceToNpc v ssb
278 giNpcFaceToPlayer v sib
279 giNpcBlendOut v sfb
280 giNpcBlendIn v sfb
281 giNpcFaceToCurrentPlayer v sb
282 giNpcResetDir v s
283 giNpcDoActionRepeat v ss
284 giNpcEndActionRepeat v s
285 giNpcEndMove v s
286 giNpcSetAng v sf
287 giCameraPrepare i s
288 giCameraRunSingle i sb
289 giCameraRunCircle i b
290 giCameraWait v
291 giFlashOutBlack v fbb
292 giFlashInBlack v fb
293 giFlashOutWhite v fbb
294 giFlashInWhite v fb
295 giFlashOutRed v fbb
296 giFlashInRed v fbb
297 giPlayMovie v s
298 giObjectDoAction v ssib
299 giStartTradeSystem v ss
300 giStartPuzzleGame v i
301 giStartJigsawGame v i
302 giOBJBlendOut v sfb
303 giOBJBlendIn v sfb
304 giMSTBlendOut v sfb
305 giMSTBlendIn v sfb
306 giShowCommonDialog v sff
307 giShowSelectDialog v s
308 giGOBMovment v sffffb
309 giShowTutorial v i
310 giShowWorldMap v
311 giGOBScale v sffb
312 giPlayerCurrentFaceToGOB v sb
313 giPlayerCurrentMovment v ffffb
314 giShowPoetry v ib
315 giNPCFlyTo v sfffb
316 giGotoLogoWait v
317 giShowCommonDialogInSelectMode v sff
318 giPlayMovieFinal v s
";
    }
}
