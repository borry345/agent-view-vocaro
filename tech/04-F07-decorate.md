### F7. 꾸미기

**7회차 6단계 — 뒤집기·뒷벽 벽 격자·벽지 1종**(GAME_DESIGN §0-67·68, ART v0.5 §2b·§4a·§4d·§6·§7, GLOSSARY v0.7 `flippable`·`wall_cell`, SPEC 16회차 F7 7·10·12·16·49·53~59행 — 아래 2단계 문장과 다르면 이 블록이 이긴다)(7회차-6 R13-67):
- **가구 데이터 스키마 개정**(ART §4a·§6): `rotatable` 삭제. `sprite = {file, height, flippable: bool, overlay: bool}`(+ 바닥 표면 행은 `variants`) — `height`(H, 1x px)·`flippable`은 `sprite` 안에 둔다(ART §4a "`furniture.json`의 `sprite` 객체: `file, height, flippable, overlay`"). 행 수준의 `height`·`sprite.dirs`·`sprite.flip`은 없고, `sprite`에 `dirs`·`flip`이 있으면 스키마가 거부해 로드 오류(ART §7 — lint L9 6단계). `cells: [n, m]`(벽 장식)은 뒷벽 벽 격자의 n열 × m행. `points[].dir` ∈ {`left`, `right`}(뒤집지 않은 상태 기준). 글자가 있는 가구는 `flippable: false`(ART §4a — 대상 목록 재검토는 ART §9-17, 6.3 6단계 열림).
- **뒤집기**(SPEC F7 10·54~56행, ART §4a): 배치 모드에서 `flippable == true`인 바닥 가구만 토글 — 저장 상태 `flipped: bool`(SPEC "위치 + 뒤집기 여부"). 뒤집어도 점유 칸(footprint w×d)은 그대로이므로 `Validate`를 다시 부르지 않고 **거부하지 않는다**(뒤집기 때문에 겹침·방 밖·문 앞 규칙에 걸리는 일이 없다). 그림은 좌우 반전(F21 6단계), 상호작용 점은 5a R54 — `(dx, dz)` → `(w − 1 − dx, dz)`, 방향 left ↔ right, 인접 점도 같은 식. `flippable == false`면 뒤집기 토글이 없고 `Economy.Flip`은 `place.not_flippable`. **회전 토글은 어떤 가구에도 없다**(`Economy.Rotate`·`place.not_rotatable` 삭제). 배치 모드 UI: `flip` 아이콘(ART §5, 구 `rotate`) = 뒤집기, 단축키는 종전 `R` 키를 뒤집기로 [기본값].
- **벽 격자**(SPEC F7 10·57·58행, ART §2b, R13-68): 뒷벽 한 면의 칸 (c, r), c ∈ [0, W)(바닥 열과 폭이 같고 세로로 맞음), r ∈ [0, 행 수)(아래부터). 벽 장식 n열 × m행은 (c, r)부터 c..c+n−1 × r..r+m−1을 차지한다. 판정(`Placement.Validate`, 5a R31 6단계): 벽 장식이 아닌 것을 벽 칸에·벽 장식을 바닥에 → `place.part_mismatch`, 열이 W를 넘거나 행이 행 수를 넘으면 → `place.out_of_room`, 다른 벽 장식 칸과 겹치거나 **문 칸**(문 열 × 행 0~2)과 겹치면 → `place.overlap`. 벽에 붙여 놓는 바닥 가구는 바닥 격자(z = 0 줄)에 속하고 벽 칸을 차지하지 않는다 — 벽 장식과 겹침 검사를 하지 않는다(SPEC F7 59행). 가려짐은 레이어 순서(벽 장식 레이어 2 < 가구·캐릭터 레이어 5 — 5a R30 6단계)로 생긴다.
- **벽지 1종**(SPEC F7 7·49행): 벽지는 뒷벽 한 면에 1종 — `dorm.surfaces.wallpaper`가 적용 중인 인스턴스 하나를 가리킨다(`ApplySurface(iid, SurfaceFace.Wallpaper)`). 2단계의 면(`left`·`right`·`both`)과 안락도 "같은 벽지 양면 = 1개" 규칙은 없어진다(5a R32 6단계). 교체로 빠진 벽지는 보관함에 남고 다시 적용해도 비용이 없다(그대로).
- **세이브 모양**(F14 6단계 v4): 바닥 가구 `placed = {part: "floor", x, z, flipped}`, 벽 장식 `{part: "wall", col, row}`, 카펫 그대로, `dorm.surfaces = {wallpaper, floor}`.

**7회차 재작성 — 격자 배치·부위 5종·안락도·세트·특수 가구**(SPEC 9회차 F7, GAME_DESIGN §3~§6, ART §2·§4)(6단계: 아래 `rotatable`·`sprite.dirs/flip`·"회전"·"벽 격자"의 왼벽·오른벽·벽지 면(`left`·`right`·`both`)·`Rotate`·`R` 키 회전 문장은 위 6단계 블록이 대체(7회차-6 R13-67·68)):
- **가구 데이터 스키마**(7회차 SPEC F7, 7회차 ART §6): `furniture.json` v2 `items[] = {id, name_key, part: "wallpaper"|"floor"|"carpet"|"floor_furniture"|"wall_deco", set_id|null,
  price, comfort, tags: [..], rotatable: bool, footprint: [w, d] (바닥 가구), cells: [n, m] (벽 장식), height (바닥 가구 H, 1x px),
  points: [{dx, dz, pose, dir, dy, overlay: bool, modes: [..], capacity}], special: null | {kind: "background", effect: "sky"} | {kind: "event", event_id, cooldown_sec, gather: [min, max]},
  kind: "desk"|"seat"|"bed"|"table"|"storage"|"special"|"deco" (작업 가구 판정 = `kind == "desk"`), sprite: {file, height, dirs: [..], flip: {..}, overlay: bool, variants}}`.
  벽지·바닥·카펫도 같은 표의 행이다(`sprite.file`·바닥 `variants` 수, SPEC F7 "가구 데이터 행" + ART §6). 6회차 키 `kind(bed|desk|…)·slot·pose·use·sprite(문자열)`는 v2로 기계 변환한다
  (`slot: floor` → `part: floor_furniture`, `slot: wall` → `part: wall_deco`, `use: work` → `kind: desk`, `pose` → `points[0].pose`). 기존 id(`desk_basic` 등)는 유지(ART §4b).
  `points[].modes` = 그 점을 쓸 수 있는 행동 모드(F21 1층), `capacity`는 동시 인원(GAME_DESIGN §4 "동시 인원"). 피아노 `gather` [기본값 [1, 2]](SPEC F7 "주변 1~2명"), 쿨다운 값은 데이터만 소유.
- **세트표**(7회차 SPEC F7): 새 파일 `sets.json` `sets[] = {id, name_key, members: [def_id..], bonus}` + `partial: {threshold, ratio}` [기본값 0.5, 0.5](SPEC F7). 1차 세트 4(ART §4c, 데이터 값).
- **배치 판정**(7회차 SPEC F7, 5a R31): 순수 함수 `Core.Dorm.Placement.Validate(DormLayout layout, PlacementRequest req, DormGrade grade, DormGeometry geo) -> PlacementResult`가 유일한 판정자다.
  거부 사유 키(`strings`): `place.part_mismatch`(부위가 자리와 다름 — 바닥 가구를 벽에·벽 장식을 바닥에·카펫을 벽에), `place.out_of_room`(footprint·카펫 영역·벽 장식 칸이 방 또는 벽 밖에
  걸침), `place.overlap`(바닥 가구 footprint끼리, 카펫끼리, 벽 장식 칸끼리 또는 문 칸과 겹침), `place.door_front`(바닥 가구가 문 앞 타일을 점유), `place.carpet_too_small`(카펫 최소 크기 미만 —
  6.4 P14). 카펫은 바닥 가구 밑에 깔릴 수 있다(겹침 검사는 카펫끼리만). 벽지는 면(`left`·`right`·`both`), 바닥은 전면 1종이라 위치 판정이 없다. 거부하면 기존 배치는 움직이지 않는다.
- **[7회차-6 폐기 — R13-67 가구 회전 폐지(ART v0.5 §4a), 대체 = 위 6단계 "뒤집기"·5a R54]** **회전**(7회차 SPEC F7, 7회차 R11, 7회차 ART §4a): `rot ∈ {0, 90, 180, 270}`, 토글 순서 0 → 90 → 180 → 270 → 0. 점유 footprint = 0·180이면 (w, d), 90·270이면 (d, w). 회전 기준점은 저장
  좌표(최소 (x, z))이고 회전 뒤 `Validate`가 실패하면 회전을 거부한다. 그림 방향 = `[sw, nw, ne, se][rot / 90]`(ART §4a). 상호작용 점 회전은 ART §4a 공식 그대로 — 0° 오프셋 (dx, dz),
  footprint w×d: 90° = `(d − 1 − dz, dx)`, 180° = `(w − 1 − dx, d − 1 − dz)`, 270° = `(dz, w − 1 − dx)`, 점의 방향도 `[sw, nw, ne, se]` 순환에서 같은 칸 수만큼 민다(5a R34). `rotatable == false`면
  회전 토글이 없다. footprint 밖(인접) 점은 그 타일이 비어 있을 때만 활성이다(ART §4a).
- **[7회차-6 폐기 — R13-68 뒷벽 한 면, 대체 = 위 6단계 "벽 격자"]** **벽 격자**(7회차 SPEC F7, 7회차 ART §2b): 오른벽 열 c ∈ [0, W), 왼벽 열 c ∈ [0, D), 행 r ∈ [0, 행 수). 벽 장식 n열 × m행(SPEC "벽 칸 수"를 n×m로 읽음)은 (벽, c, r)부터 c..c+n−1 × r..r+m−1을 차지한다.
- **안락도 합산**(7회차 SPEC F7, 5a R32 — 위임 답): `comfort = Σ_def Σ_k comfort(def) × dup[k] + Σ_set setBonus`. k = 같은 `def_id`의 k번째 배치(0부터, 저장 `iid` 오름차순),
  `dup = furniture.json comfort.dup_factors` [기본값 [1, 0.5, 0.25]](SPEC F7 — 마지막 값이 이후 반복). 대상 = 배치된 바닥 가구·벽 장식·카펫과 적용 중인 벽지·바닥(면 2개에 같은 벽지면 1개로 센다),
  보관함·고아 제외. 세트: 배치된(적용 중 포함) 멤버 `def_id` 수 p, 멤버 수 n → p = n이면 `bonus`, `p / n ≥ threshold`이고 p < n이면 `bonus × ratio`, 그 밖 0. 결과는 `double`이고
  6회차 `comfort_cap`(100)으로 자르지 않는다(SPEC F7 식에 상한 없음) — 상한은 효과 쪽에서만 쓴다. HUD 표시는 내림 정수.
- **안락도 효과**(7회차 SPEC F3·F8, 7회차 R5): 기분 보정은 6회차 식 `f = 1 + comfort_effect × clamp(C, 0, cap) / cap`을 유지(`cap = comfort_cap` [기본값 100] — 6회차 데이터 값).
  환산 배율 = `1 + bonus_max × clamp(C, 0, cap) / cap`, `bonus_max` [기본값 0.10](SPEC F3 최대 +10%) — C = 0이면 1.0, C ≥ cap이면 정확히 1.10(SPEC F3 수용 기준). 정수 산술로
  `bp = floor(10000 × bonus_max × clamp(C,0,cap)/cap)`(베이시스 포인트)를 구하고 `Economy.CreditTokens`가 가중 토큰에 `(10000 + bp) / 10000`을 곱한 뒤(`SaturatingMath`) 기존 나머지 규칙으로
  환산한다. 안락도는 적용 시점 값(따라잡기도 현재 안락도) — 5a R33.
- **특수 가구 2종**(7회차 SPEC F7): 창문(`special.kind == "background"`)은 배치 즉시 하늘을 그리고(F21 하늘 클리핑), 보관함으로 가면 사라진다. 피아노(`kind == "event"`)는 F21 자유 행동에서
  선택될 때만 이벤트(연주 포즈 `play_piano` + 인접 `stand` 점에 1~2명 모임 + 연대기 `piano_concert` 1줄 + 인스턴스별 쿨다운)를 시작한다. 이벤트 중 연주자나 모인 캐릭터의 상태가 바뀌면
  그 캐릭터는 즉시 빠지고, 연주자가 빠지면 이벤트가 끝난다(상태 동일성).
- **상점·보관함 부위 확장**(7회차 SPEC F7): 세이브 `furniture[]`가 모든 부위의 소유 인스턴스를 담는다(벽지·바닥·카펫 포함 — 구매 즉시 `placed = null`). 벽지·바닥의 "적용"은 `dorm.surfaces`
  가 인스턴스 `iid`를 가리키는 것이고, 교체로 빠진 인스턴스는 보관함에 남아 다시 적용해도 비용이 없다. 되팔기 없음. `Economy`에 `Place(iid, PlacementRequest)`·`Unplace(iid)`·`Rotate(iid)`·
  `ApplySurface(iid, face)`를 둔다(6회차 `Place(string iid, SlotRef slot)` 대체).
- **배치 모드 UI**(7회차 SPEC F7, 7회차 R5): HUD "꾸미기" 버튼으로만 진입, 부위 탭 5(ART §5), 커서 아래 타일·칸에 `tile_ok`/`tile_bad`(`cell_ok`/`cell_bad`) 하이라이트(판정은 `Validate`),
  `R` 키·`rotate` 아이콘 = 회전(6단계: `R` 키·`flip` 아이콘 = 뒤집기, `flippable` 가구만(7회차-6 R13-67)), `return` 아이콘 = 보관함으로, 캐릭터 클릭 무시, `Esc` 종료. 가구 클릭은 배치 모드 밖에서 무동작(SPEC F21).

- **[7회차 폐기 — SPEC 9회차 F7, 대체 = 위 "가구 데이터 스키마"]** `furniture.json` 행: `id, name_key, kind(bed|desk|sofa|deco|…), slot(floor|wall), price, comfort, pose(포즈 키 |
  null), use(work|rest|sit|none), sprite`. `items.json`(간식류): `id, name_key, price, sprite`. 캐릭터×물건 예외:
  `items.json`의 `snack_exceptions: []`(1차 비어 있음).
- **[7회차 폐기 — SPEC 9회차 F7, 대체 = 5a R18 v2 `furniture[].placed`]** 세이브: `furniture[] = {iid, def_id, placed: {slot_type, index} | null, owner_char|null, is_default}`;
  `items = {item_id: count}`.
- **[7회차 폐기 — SPEC 9회차 F7, 대체 = 위 "안락도 합산"]** **쾌적도 합산**(위임 답): `comfort = min(Σ 배치된 가구의 comfort, comfort_cap)`, `comfort_cap = 100`[기본값].
  바닥·벽 모두 포함, 보관함 제외.
- **[7회차 폐기 — SPEC 9회차 F7, 대체 = 위 "배치 판정"(점유된 자리에 놓으면 밀어내지 않고 거부)]** 배치 규칙: 슬롯 종류 불일치 거부, 점유 슬롯에 배치하면 기존 가구는 `placed=null`(보관함).

TA(2회차 N1)
- TA7-1 **(7회차 폐기 — SPEC 9회차 F7: 슬롯 폐기, 대체 TA7-4)**: 바닥 가구를 벽 슬롯에 `Economy.Place`하면 `TxResult(Ok: false, ...)`, 상태 무변경(5회차 #3).
- TA7-2 **(7회차 폐기 — SPEC 9회차 F7: 점유 시 밀어내기 폐기·쾌적도 상한 폐기, 대체 TA7-5·TA7-7)**: 점유된 슬롯에 배치하면 기존 가구 `placed=null`, 쾌적도 = 배치된 가구 합(보관함 제외, 상한 100).
- TA7-3: 데이터에서 사라진 가구(`def_id` 고아)는 세이브에 남고 쾌적도·화면에서 빠진다. (7회차 유지 — "쾌적도"는 안락도로 읽는다)
- TA7-4(7회차 SPEC F7): `Placement.Validate` — 바닥 가구를 벽 칸에, 벽 장식을 바닥에 놓으면 `place.part_mismatch`. footprint가 W 밖으로 1칸 걸치면 `place.out_of_room`. 문 앞 타일 점유는
  `place.door_front`. 거부 뒤 레이아웃 무변경.
- TA7-5(7회차 SPEC F7): 점유된 타일에 다른 바닥 가구를 놓으면 `place.overlap`이고 기존 가구는 그대로다. 카펫 둘이 한 타일이라도 겹치면 거부, 카펫 위 바닥 가구는 허용.
- TA7-6 **[7회차-6 폐기 — R13-67 회전 폐지, 대체 = TA7-11]**(7회차 SPEC F7, 7회차 R11): 2×1 회전 가능 가구를 토글하면 rot 0→90→180→270→0, 점유가 (2,1)→(1,2)→(2,1)→(1,2). 회전 결과가 벽 밖·겹침이면 rot 무변경. `rotatable == false`면
  `Rotate`가 `place.not_rotatable`. 상호작용 점 (dx, dz) = (0, 0)·w=2·d=1 → 90°에서 (0, 0), 180°에서 (1, 0), 270°에서 (0, 1)(ART §4a 공식), 방향은 한 칸씩 민다.
- TA7-7(7회차 SPEC F7): 같은 가구(안락도 10) 3개 배치 → 기여 10 + 5 + 2.5. 세트 멤버 4종 중 2종 배치(임계 0.5) → 보너스 × 0.5, 4종 → 전액, 1종 → 0. 보관함 가구는 0.
- TA7-8(7회차 SPEC F3): 안락도 0 → 환산 배율 정확히 1.0, 안락도 ≥ cap → 정확히 1.10(정수 산술 검증), 그 사이는 단조 증가.
- TA7-9 **[7회차-6 폐기 — R13-67 벽지 1종(뒷벽 한 면), 대체 = TA7-12]**(7회차 SPEC F7): 벽지 A를 양쪽에 적용 후 오른쪽만 B로 바꾸면 A·B 둘 다 소유 목록에 있고 A를 다시 적용해도 재화 무변경.
- TA7-10(7회차 SPEC F7): 창문을 보관함으로 되돌리면 하늘 레이어 항목이 0개, 피아노 이벤트는 쿨다운 안에 다시 시작되지 않는다(가짜 시계).
- TA7-11(7회차-6 R13-67, SPEC F7 54·55·56행): `flippable` 2×1 가구(점 (0, 0)·`dir: "right"`)를 `Economy.Flip` → `flipped` 참, 점유 칸 {(x0, z0), (x0+1, z0)} 그대로, 점은 (1, 0)·`"left"`(R54). 그 가구가 문 앞 타일 옆·다른 가구와 맞닿은 자리여도 뒤집기는 성공한다(거부 0). 다시 `Flip` → 원래대로. `flippable == false` 가구는 `place.not_flippable`·상태 무변경이고 배치 모드에 뒤집기 토글이 없다. `src/**`에 `Economy.Rotate`·`RotatePoint`·`not_rotatable`이 없다(정적 검사). 세이브 왕복 뒤 `flipped`가 같다.
- TA7-12(7회차-6 R13-67, SPEC F7 49행): 벽지 A 적용 → B 적용 → `dorm.surfaces.wallpaper == B`, A·B 둘 다 소유 목록에 있고 A를 다시 적용해도 재화 무변경. 안락도에 들어가는 벽지는 적용 중인 1개뿐. `ApplySurface`에 면 인자(`left`·`right`·`both`)가 없다.
- TA7-13(7회차-6 R13-68, SPEC F7 57·58행): `Placement.Validate` 벽 장식 — 2×1 액자를 (W − 1, 0)에 → `place.out_of_room`, 1×2 액자를 행 2에 → `place.out_of_room`(행 수 3), 문 열 c의 (c, 1)에 걸치게 → `place.overlap`, 이미 놓인 시계 칸과 겹치게 → `place.overlap`, 빈 칸 → 성공. 바닥 가구를 벽 칸에 → `place.part_mismatch`, 벽 장식을 바닥 칸에 → `place.part_mismatch`.
- TA7-14(7회차-6 R13-68, SPEC F7 59행): z = 0 줄에 책상(2×1)을 놓고 그 바로 위 벽 칸 (x0, 0)에 액자를 놓으면 둘 다 배치된다(책상은 벽 칸을 차지하지 않음). `DepthOrder`에서 액자는 책상·모든 캐릭터보다 먼저 그려진다(TA21-16과 짝).

