# TODO

> 기준: `main` = `622baee 포만감 시스템 추가` 시점 코드/에셋 조사 결과. (2026-12-21 갱신)
> 🎨 = 디자인(아트/UI/기획 데이터) 작업 필요, 🛠 = 코드 작업 필요.
> 🔀 = main에 아직 병합되지 않은 작업 브랜치에서 진행 중 (아래 0번 참고).

---

## 0. 🔀 병합 대기 중인 작업 브랜치

main에는 아직 없음. 병합되면 아래 항목들의 상태가 바뀜.

| 브랜치 | 내용 | 관련 TODO |
|---|---|---|
| `claude/pixel-dungeon-monster-analysis-9ef70d` | 명중/회피·치명타·기습 전투 공식, 수면/배회/추적 AI, 이동/공격 속도 분리, 몬스터 특수 능력(MonsterAbility) 기반 | 5번 치명타/회피 |
| `claude/open-beta1-20-floor-structure-6ee671` | 20층 구조, 5층마다 보스 4종, 보스 생존 중 계단 잠금, 클리어 화면 | 5번 층 수/보스/엔딩 |
| `claude/order-system-setup-0787cc` | 주문서 시스템(감정/강화/정화), 인벤토리 대상 선택 모드 | 5번 스크롤 |
| `claude/monster-types-balance-baccaa` | 2개월 뱃지 몬스터 4종 추가, 층별 스폰 범위 | 2번 몬스터 |
| `claude/escape-range-separation-8db60d` | Flee 행동 분리, 원거리 몬스터는 붙어도 원거리 공격 | — |

- [ ] 🛠 위 브랜치 병합 순서 정리 (`MonsterController.cs`, `MonsterData.cs`, `DungeonBootstrap.cs`, `Game.unity`를 여러 브랜치가 같이 고쳐 충돌 예상)

---

## 1. 🎨 아트 — 임시 색 사각형으로 그려지고 있는 것 (우선순위 높음)

지금 `SpriteUtils.CreateSolidSprite` / `GetSharedWhiteSquare`로 색만 칠한 1x1 사각형을 쓰는 곳들. 화면 인상 대부분을 차지함.

### 던전 타일 (`Core/DungeonRenderer.cs`)
- [ ] 바닥 타일 (기본 + 변형 2~3종으로 반복감 줄이기)
- [ ] 벽 타일 (상/하/좌/우/모서리 구분 — 오토타일 규칙 필요 시 🛠 Tilemap + RuleTile 전환)
- [ ] 문 (닫힘/열림)
- [ ] 계단(출구) — 현재 남색 사각형
- [ ] 방 타입 구분이 지금은 **디버그 색**(입구=초록, 출구=빨강, 보물=노랑, 통로=회색)임
  - [ ] 기획: 방 타입을 플레이어에게 보여줄지 결정 (보여준다면 바닥 장식/소품으로, 아니면 디버그 색 제거)
  - [ ] 보물방 소품(상자, 받침대 등), 입구방 표식
- [ ] 안개(FogOfWar) 탐험한 영역 표현 — 지금은 밝기만 곱함. 톤/색감 정의 필요

### 타일 효과 (`Core/TileEffectManager.cs`)
- [ ] 화염 타일 스프라이트/애니메이션 (지금 주황 반투명 사각형)

### 함정 (`Data/trapdata/*.asset`)
- [ ] Spike Trap — `detectedSprite`, `triggeredSprite` 비어 있음
- [ ] Fire Trap — `detectedSprite`, `triggeredSprite` 비어 있음

### 투사체 (`MonsterController.cs:225`)
- [ ] 원거리 몬스터(Leuttang) 투사체가 `projectileColor` 사각형 → `sprite/Monster/Duck/bullet.aseprite` 있음
  - [ ] 🛠 `MonsterData`에 `projectileSprite` 필드 추가 후 연결
- [ ] 플레이어 투척 아이템 비행 연출 확인 (아이콘 그대로 날아가는지)

### UI 바/게이지
- [ ] HP 바(머리 위, `Entities/HealthBar.cs`), HUD의 HP/XP/포만감 바(`UI/PlayerHUD.cs`) — 흰 사각형 + 색. 프레임/아이콘 디자인

---

## 2. 🎨 아트 — 에셋에 비어 있는 슬롯

### 아이템 아이콘
- [ ] **식량(Ration)** — `icon` 없음 → 필드에 주황 사각형으로 표시됨
- [ ] 포션 3종(Heal/Strength/Fire)이 모두 같은 아이콘 참조 — 미감정 외형(appearance)과 별개로 감정 후 아이콘 필요한지 기획 결정
- [ ] 포션 외형(appearance) 색: Dark_Red / Sky / Yellow **3종뿐** → 포션 종류 늘리면 부족. 최소 6~8색 준비
- [ ] 아이템 타입 중 **Scroll / Wand / Misc**은 데이터 에셋 자체가 없음 (아이콘 + 외형 이름 풀 포함)
  - 🔀 주문서: 정화·강화 주문서 에셋 + 외형 `Rune`, `Seal` 2종 추가됨 — 모두 `icon` 비어 있음
  - [ ] 🎨 주문서 아이콘 + 외형(룬 문양 등) 여러 종 — 감정 주문서는 효과만 있고 에셋 없음

### 몬스터 (`Data/monster/*.asset`)
| 몬스터 | sprite | idle | walk | attack |
|---|---|---|---|---|
| Leuttang (원거리) | ✅ | ❌ | ❌ | 1프레임 |
| ManeulDan | ✅ | ❌ | ❌ | 4프레임 |
| Sigyang | ✅ | ❌ | ❌ | 1프레임 |
| Yeoneo | ✅ | ❌ | ❌ | 4프레임 |
- [ ] 4종 모두 idle / walk 애니메이션 없음
- [ ] Leuttang, Sigyang 공격 애니메이션 1프레임 → 보강
- [ ] 피격/사망 연출 (지금은 HitFlash 붉은 틴트만)
- [ ] 몬스터 종류 추가 시 층별 등장 테이블 기획
  - 🔀 층별 스폰 범위는 기획·구현됨. 2개월 뱃지 4종(`*_2M`)은 **1개월 스프라이트를 그대로 재사용** → 🎨 구분되는 외형(색 변형이라도) 필요
- [ ] 🔀 보스 4종(Big Yeoneo/Leuttang/Sigyang/ManeulDan)이 **일반 몬스터 스프라이트를 1.6배 확대 + 색 틴트**한 임시 상태 → 🎨 보스 전용 스프라이트·애니메이션
- [ ] 🔀 몬스터 상태 표시: 수면(Zzz)/추적 발견(!)/경계/도주 아이콘 — AI 상태 머신이 생기면서 플레이어가 상태를 알 수 있어야 기습 플레이가 성립

### 플레이어 캐릭터 (`Data/playerdata/*.asset`)
- [ ] 4종 모두 `idleFrames` 비어 있음 (walk/attack은 있음)
- [ ] `portrait`가 `baseSprite`와 동일 → 캐릭터 선택 화면용 전용 초상화
- [ ] 4종 모두 `description` 비어 있음 → 캐릭터 소개 문구

### 특성(Talent) (`Data/playerdata/Talents/*.asset`)
- [ ] 4개 특성(딱/첫타/피흡/속도) 모두 `icon`, `description` 비어 있음
- [ ] **4개 캐릭터가 전부 같은 특성 4개를 공유** → 캐릭터별 고유 특성 기획 필요 (클래스당 4개 × 4클래스)

### 장비
- [ ] 2~4티어 무기/방어구의 이름·아이콘 — 티어는 나온 층으로 정해지고(`EquipmentTiers`) 지금은 1티어와 같은 이름·아이콘에 "(2티어)"만 붙음
- [ ] 무기/방어구/힘반지/수호반지 1종씩만 존재 — 종류 확장 시 아이콘 추가
- [ ] 장비 `description` 전부 비어 있음
- [ ] 착용 시 캐릭터 외형 변화 여부 기획 (안 한다면 그대로)

---

## 3. 🎨 UI — IMGUI(OnGUI) 시연용 화면을 정식 UI로

`OnGUI` 기반이라 기본 스킨 버튼/라벨 그대로 나오는 화면들. uGUI(Canvas + TMP)로 옮기면서 레이아웃·스킨 디자인 필요.

- [ ] 메인 메뉴 (`UI/MainMenuUI.cs`) — 타이틀 로고, 배경, 버튼 스킨
- [ ] 캐릭터 선택 (`UI/CharacterSelectUI.cs`) — 초상화 카드, 설명/스탯/특성 미리보기
- [ ] 일시정지 (`UI/PauseMenu.cs`)
- [ ] 게임 오버 (`UI/GameOverUI.cs`) — 사망 원인, 도달 층, 처치 수 등 결과 요약
  - 🔀 20층 클리어 화면이 같은 OnGUI 화면을 재사용 → 클리어 전용 디자인 필요
- [ ] 머리 위 HP 바 (`Entities/HealthBar.cs`)
- [ ] (개발용) DevConsole은 유지 — 디자인 대상 아님

이미 uGUI인 화면도 색 상수만 박혀 있는 상태:
- [ ] 인벤토리 (`UI/InventoryScreen.cs`, `UI/SlotView.cs`) — 슬롯 프레임, 선택/장착 표시, 아이템 툴팁
  - 🔀 주문서 대상 선택 모드 추가됨 → 선택 가능/불가 슬롯 구분, 안내 문구 디자인
- [ ] 특성 화면 (`UI/TalentScreen.cs`) — 특성 아이콘, 레벨 핍, 투자 버튼
- [ ] HUD (`UI/PlayerHUD.cs`) — 바 프레임, 층 표시, 포만감 상태(배부름/배고픔/굶주림) 아이콘
  - [ ] 🔀 보스 HP 바(화면 상단), 보스층 진입 연출, 계단 잠김 표시
- [ ] 메시지 로그 (`Core/MessageLog.cs`) — 배경 패널, 색 규칙(Good/Bad/Highlight) 정리
- [ ] 던지기 조준 (`Core/ThrowTargeting.cs`) — 커서/사거리/경로 표시
- [ ] 🛠 공통 UI 테마(색 팔레트, 폰트 크기, 패널 스프라이트)를 한 곳(ScriptableObject 등)으로 모으기 — 지금 각 스크립트에 `new Color(...)` 하드코딩

---

## 4. 🎨 연출 / 사운드
- [ ] 사운드 **전무** (AudioSource/AudioClip 사용처 없음) — BGM(메뉴/던전), 효과음(공격, 피격, 줍기, 계단, 함정, 레벨업, 포션)
- [ ] 레벨업 / 특성 포인트 획득 연출
- [ ] 층 이동 전환 연출 (페이드 등)
- [ ] 데미지 숫자 팝업 여부 기획
- [ ] 🔀 빗나감(MISS)/치명타/기습 연출 — 지금은 메시지 로그에만 표시
- [ ] 화면 흔들림/피격 플래시 등 타격감

---

## 5. 🛠 기획·코드 (디자인 결정이 먼저 필요한 것)
- [ ] 클래스 시작 스탯 `startingHP/Attack/Defense`가 **미사용** (`PlayerController.cs:112`) — 클래스별 수치 기획 후 반영
- [ ] 소비 효과 `Haste`는 코드 있음, 해당 포션 에셋 없음 → 신속 포션 에셋 추가
- [ ] 스크롤/완드 효과 기획 (감정 스크롤, 순간이동, 마법 미사일 등)
- [ ] 반지 특수 효과 (`Equipment.cs:20` "나중에 확장")
- [ ] 저주/강화 아이템 표현 (ItemInstance에 상태는 있음 → 아이콘 테두리/색 등 UI 표시 방식)
- [ ] 화염 확산 규칙 (`TileEffectManager.cs:11` — 현재 확산 없음)
- [ ] 독 등 상태이상 (DamageEvents에 확장 자리 있음)
- [x] 🔀 치명타/회피 (`CombatResolver.cs:20`) — `pixel-dungeon-monster-analysis` 브랜치
- [x] 🔀 층 수, 보스, 엔딩 조건 — `open-beta1-20-floor-structure` 브랜치 (20층, 5층마다 보스)
- [ ] 🔀 보스별 고유 패턴 — 지금 보스는 수치만 큰 일반 몬스터. MonsterAbility 기반 병합 후 기획
- [ ] 🔀 몬스터 특수 능력 기획 (MonsterAbility 훅은 생겼고 실제 능력 에셋은 없음)
- [ ] 🔀 감정 주문서 에셋 생성 및 등장 확률 (외형도 1종 더 필요)
