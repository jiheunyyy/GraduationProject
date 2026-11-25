# 몬스터 데이터베이스 — Signal Hunter

## 제품과 데이터 경계

- 기존 두더지 몰이 브랜치: `feature/prototype-voice-cozy-ui` (`92e6051` 보존).
- 새 게임 브랜치: `codex/signal-hunter`.
- 공통 AR·몰이·전투·손 인식 코드는 재사용한다. 게임 이름, 화면, 저장 경로, Android 패키지, 밸런스 에셋은 분리한다.
- 새 게임 전용 데이터의 진입점은 `Assets/_Project/Games/SignalHunter/Settings/Content/Catalog.asset`이다.
- 계획의 여러 데이터베이스 참조는 `SignalHunterCatalog` 하나에 모았다. 기존 `PrototypeSettings`가 새 게임의 도감·성장 정책에 의존하지 않도록 하는 제품 경계다. 몬스터·프로필·마법·재료·아이템·레시피는 개별 에셋으로 편집한다.
- `SignalHunterApp.Awake`와 검증에서 같은 `catalog.Validate(settings)`를 호출한다.

## 선택 및 스냅샷

`MonsterSelection.Select`는 **관측된** Walkable 셀의 최다 재질을 구한다. 스캔 주변을 채우는 미관측 할로 칸(Earth로 기록됨)은 투표하지 않는다. 동률이면 열거 순서가 빠른 재질을 쓴다. 모든 등록 몬스터가 후보이며 선호 재질의 가중치는 `preferredFloorBonus`(3)를 곱한다. 빈 필드/가중치 합 0이면 기본 몬스터를 쓴다. 같은 후보 순서와 시드는 같은 결과를 낸다. 결과에는 ID·최다 재질·점유율·추첨 이유가 있다.

선택은 필드를 확정하는 `FieldLifecycle.Confirm`(PC는 필드를 준비하는 `Restart`)의 규칙 생성 전에 한 번 일어난다. 스캔 미리보기(`Step`)와 재도전(`Restart`)은 현재 대상을 유지하고, `BeginScanning`(새 스캔, PC의 탐험 진입)이 다음 확정에서 다시 선택하게 한다. 선택되면 새 런타임 복사본을 만들고 모델·초상화·규칙을 재연결하며 같은 ID여도 새 복사본을 적용한다. 선택/검증이 실패하면 현재 복사본을 유지하고 세션당 경고를 한 번 기록한다. 포획 전투는 그 개체를 다시 복사한다.

초기화와 라운드 교체는 `BindHuntMonster`를 함께 사용한다. Board의 프리팹 참조뿐 아니라 생성된 모델, 회전, 굴 클리핑, 접지 그림자도 교체한다. 한 번도 활성화되지 않은 스캔 미리보기는 Unity의 OnDestroy 호출을 보장할 수 없어 교체 시 그림자 자원을 명시적으로 해제한다.

| 몬스터 (ID) | 선호 바닥 | 속성 | 이동 속도 / 숨 | 드랍 |
|---|---|---|---|---|
| 두더지 (`mole`) | 흙 | 대지 | 기준 / 100초 | 털 1~2 |
| 버럭버섯 (`grass_mole`) | 풀 | 바람 | 1.2배 / 85초 | 털 1, 가죽 조끼 제작법 20% |
| 솔방울돼지 (`frost_mole`) | 물 | 얼음 | 0.85배 / 120초 | 발톱 1 |
| 허수까마귀 (`spark_mole`) | 돌 | 번개 | 1.4배 / 70초, 놀람 숨 손실 0.25 | 발톱 1 |
| 주먹찔레 (`ember_mole`) | 모래, 나무 | 불 | 기준 / 110초, 놀람 숨 손실 0.15 | 털 1~2 |

두더지를 뺀 네 종은 2026-11-24에 색상 변형 두더지에서 Crazy Critter Crate 모델(Moped, CC BY 4.0)로 바꾸고 이름과 도감 설명을 새로 지었다. 저장 데이터와 맞추기 위해 ID는 `*_mole` 그대로 둔다. 모델·애니메이터·몰이 크기·초상화 구도는 `AgentScripts/Setup/ApplyCritter.cs`가 만든다. 속성 다섯 종마다 몬스터가 하나씩 있고, 네 종은 `<id>_hunt` 몰이 프로필을 따로 가져 이동 속도·숨·놀람 반응이 다르다(수치는 임시). 전투 프로필도 몬스터마다 따로 있다. 네 종은 스킨 메시 하나를 높이로 머리·몸통으로 나누고, 전투 규칙은 두더지와 같다.

보스는 네 단계다. 1단계 해골 병사(대지, HP 160, 경험치 150, 골드 50, 발톱 1~2 + 가죽 조끼 제작법 100%), 2단계 성난 고목(바람, HP 200, 경험치 250, 골드 100, 발톱 2~3), 3단계 푸른 도깨비(얼음, HP 240, 경험치 400, 골드 160, 발톱 3~4), 4단계 눈알 골렘(번개, HP 280, 경험치 600, 골드 240, 발톱 4~5). 2~4단계는 빠른 참참참(피해 20/25/30)과 내려찍기(피해 45/55/65) 두 패턴을 쓴다. 3·4단계 수치는 2026-11-25에 모델을 넣으며 정한 임시값이다. 체력은 가장 약한 마법(피해 16, 몸통 기준) 열 번 안팎으로 1단계를 잡을 수 있게 맞췄고, 단계마다 두세 번씩 더 든다. `BattleCompletion`에 단계 번호와 스냅샷 보상이 포함된다. 클리어한 다음 단계까지 입장 가능하다. 재도전은 패배·중단한 전투에만 있으며 해당 개체와 보상을 유지하고 새 전투 ID 및 도전 횟수를 사용한다. 승리한 전투는 클리어로 끝나고 단계 목록으로 돌아간다. 기존 단계 없는 테스트 보스는 원래 testBoss 경로를 유지한다.

## 마법·재료 스키마

- `SpellAcquisition.Level`: 지정 레벨에서 자동 해금.
- `RecipeCraft`: `craftedSpellIds`에 있을 때만 사용 가능. 레벨/레시피 소지만으로 해금되지 않는다.
- 기존 21종은 Level. 1동작 Lv.1·16 피해, 2동작 Lv.2·24 피해, 3동작 Lv.3/4/5·32/40/48 피해, 그중 지진·연쇄 번개는 Lv.6·56 피해(임시 밸런스). 같은 마법의 레벨 비례 위력 증가는 없다.
- 전투는 전체 데이터 검증 후 사용 가능 항목을 복사한다. 잠긴 데이터의 오류도 감추지 않는다.
- 제작형 검증 에셋은 `Settings/Combat/Spells/Test/CraftSpell.asset`에만 있으며 실제 마법 목록에는 없다.
- `ElementDefinition`과 카탈로그의 방향별 상성 표를 마법→몬스터, 보스 공격→슬롯별 방어구의 실제 피해에 적용한다. 빈 속성/미등록 관계는 1배다.
- `MaterialAsset`, `ItemDefinition`(Consumable/Equipment), `RecipeDefinition`을 개별 SO로 관리한다. 소모품은 기존 HuntItemAsset을 참조한다.
- 잘못된 ItemKind, 필수 목록/참조 누락, 유효하지 않은 속성 색을 검증에서 거부한다. 소모품의 장비 수치는 적용하지 않으며 시작 시 경고한다.
- 레시피 결과는 마법 또는 아이템 하나다. 제작형 마법마다 등록된 레시피가 하나 있어야 한다. 재료/레시피 드랍은 확률·수량·중복·등록 참조를 검증한다.
- 재료·레시피는 일반몹/보스 토벌 승리 시 지급한다. 제작의 재료/골드 소비, 결과 지급, 슬롯별 장착 및 체력·피해 감소 적용을 연결했다.

## 진행도 v4

`persistentDataPath/SignalHunter/progress.json`에 경험치, 골드(`long gold`, 0 이상), 지급 ID, 도감, 레시피/제작 마법 ID, 보스 클리어 단계, AP·BP를 저장한다. 저장 호환성을 위해 충전 필드 이름 `explorationCharges`/`bossCharges`는 유지한다. 이벤트 종류별 접두사를 붙인 하나의 `grantedSources` 목록으로 중복을 방지한다.

v3의 `inventory`에 이어 v4는 골드를 추가한다. v1/v2/v3을 읽으면 기존 상태를 보존하고 없는 필드는 빈 인벤토리/골드 0으로 초기화하며, 다음 저장 재시도에서 v4를 기록한다. 이전에 정산한 전투에 골드를 소급 지급하지 않는다. 지원하지 않는 미래 버전은 그대로 보호한다.

- 발견: `seen:<roundId>` — 실제 몰이 시작.
- 포획: `captured:<roundId>` — 몰이 성공.
- 토벌: `defeated:<encounterId>` — 포획 전투 승리.
- 경험치: `round:<roundId>`. 전투 경험치+골드+재료+레시피: `battle:<encounterId>` 하나로 함께 지급·저장·복구.
- 보스 해금: `bossStage:<encounterId>`.
- 소모: `spend:<roundId>`, `bossSpend:<encounterId>`.

읽기 실패 시 원본 파일을 덮지 않는다. 발생 순서와 시각을 보존한 pending 이벤트를 모으고 2초 간격으로 재시도한다. 복구 후 디스크에 pending을 합치고 실제 Player 객체를 교체하여 레벨·해금·UI도 동기화한다. 결과 화면에 이미 보여 준 ID의 문구는 복구 병합이 덮지 않고, 보여 준 적 없는 ID만 병합 결과를 쓴다. 읽기 실패·미래 버전·미저장 보상이 있는 동안에는 `CanSpend=false`로 탐험 시작·보스 입장·제작·장착을 잠근다. 새 몰이가 시작되면 이전 라운드와 전투의 결과 문구를 지운다.

저장은 임시 파일→원자적 교체, 이전 유효 파일은 `.bak`에 보관한다. 손상 파일은 `.corrupt-*`로 보존하되 저장소 인스턴스당 한 번만 복사한다(백업이 미래 버전이거나 잠겨 있어 복구가 계속 실패해도 재시도마다 늘어나지 않는다). 미래 버전은 읽기 잠금 상태로 두고 덮지 않는다. 모바일 강제 종료 시 메모리에만 남은 pending 이벤트까지 보장하는 저널은 이번 범위에 없다.

JSON 버전 헤더를 현재 스키마의 필드보다 먼저 확인한다. 미래 버전이 경험치 필드를 없애거나 타입을 바꾸어도 원본/백업을 보호한다. 지원 버전 안에서도 `grantedSources`·`knownRecipeIds`·`craftedSpellIds`·`codex`가 배열이 아니거나 `inventory`·충전 필드가 객체가 아니면 손상으로 취급해 `.corrupt-*`로 보존하고 기본값으로 읽어 들이지 않는다(JsonUtility는 타입 불일치를 조용히 기본값으로 바꾸기 때문이다). 복구 중 이미 지급된 보상은 결과 화면에 "이미 지급된 보상"으로 표시한다.

## 콘텐츠 일괄 입력용 스키마

이번 확장은 데이터 구조와 검증·저장 호환성을 준비한 것이다. 부위 파괴·품질 선택은 포함하지 않는다. 출시 데이터에는 제품에서 각 시스템에 도달할 수 있도록 임시값을 채웠다: 장착 슬롯 `body`(몸통) 하나, 가죽 조끼의 슬롯 지정(무속성), 보스 1·2단계 속성(대지·얼음)과 발톱 드랍, 1단계 보스와 풀두더지의 가죽 조끼 제작법 드랍. 제작형 마법은 출시 데이터에 없으며 어떤 마법을 제작형으로 바꿀지는 별도 결정이다.

| 대상 | 입력 위치와 필드 | 규칙 |
|---|---|---|
| 재료 | `MaterialAsset`: id, displayName, description, icon | ID는 저장 후 변경하지 않는다 |
| 재료 드랍 | 일반몹/보스의 `drops`: material, minimum, maximum, chance | 등록 재료, 수량 1 이상, 확률 0~1, 같은 표 중복 금지 |
| 레시피 드랍 | `recipeDrops`: recipe, chance | 등록 레시피를 참조. 수량 대신 영구 소유 ID로 관리 |
| 제작 | `RecipeDefinition`: ingredients(material, amount), resultItem 또는 resultSpell, **resultAmount, goldCost** | 재료·골드 비용은 제작 1회 기준. 골드 비용 0 이상. 결과는 정확히 하나. 결과 수량 양수, 영구 습득 마법은 1 |
| 골드 보상 | 일반몹 `MonsterDefinition.goldReward`, 단계 보스 `BossStage.goldReward` | 0 이상의 정수. 일반몹 10 G, 보스 1~4단계 50/100/160/240 G 임시값. 전투 스냅샷으로 고정, 실패·포기 0 |
| 장착 슬롯 | **EquipmentSlotDefinition**: id, displayName, icon, **elementWeight** → Catalog.equipmentSlots | 슬롯당 장비 한 개. 가중 평균 모드에서 elementWeight 사용(기본 1, 0이면 제외) |
| 아이템·방어구 | `ItemDefinition`: id, displayName, description, icon, kind, consumable, damageReductionPercent, bonusHealth, **equipmentSlot, element** | 장비만 슬롯·방어 능력치·속성을 사용. null 속성은 무속성 |
| 보스 속성 | `BossStage.element`, description | 등록 속성 또는 null. 단계별 모델은 기존 boss 정의의 combatProfile.prefab |
| 일반몹 | `MonsterEntry`와 MonsterDefinition의 모델·초상화·huntProfile·combatProfile | 숨/이동과 전투 HP/부위/움직임은 기존 개별 프로필 사용 |
| 마법 | `AttackSpellDefinition`: 기존 id, displayName, sequence, damage, acquisitionMode, unlockLevel, elementId, presentation + **description, icon** | 제작형은 RecipeCraft. 레시피 역참조를 마법에 추가하지 않는다 |
| 보스 공격 | `MonsterCombatProfile.attacks`: **id, elementId** + 이름·피해·방향 가중치·예고 시간·회피 각도 | elementId가 비어 있으면 보스 속성 사용. 지정 시 등록된 속성 ID. 실행 종류는 CameraDirection |
| 공격별 연출 | **attackPresentations**: attackId, animationTrigger, effectPrefab, sound | 같은 프로필의 명시적 공격 ID 참조, 중복 금지. 값은 선택적으로 입력 |

장비의 슬롯은 콘텐츠 작성 전 null로 둘 수 있다. 실제 장착 후보로 사용할 때는 반드시 슬롯을 지정한다. 슬롯/속성 참조가 지정되어 있으면 카탈로그 등록 여부를 검증한다. 소모품에 장비용 필드를 넣으면 경고한다.

### 드랍 실행 규칙

일반몹은 `MonsterEntry`, 단계 보스는 `BossStage`의 표를 사용한다. 각 행을 독립적으로 추첨하며 재료 수량은 minimum~maximum 양끝을 포함한다. 전투 생성 때 표를 ID/값으로 복사한 `LootTable`을 만들고 한 번 추첨한다. 결과인 `LootReward`는 변경 불가능한 수량/레시피 ID 목록이다. 전투 실패·포기·미완료는 빈 보상을 내보낸다. 보스 재도전은 표를 유지하되 새 전투 ID와 새 추첨을 사용한다.

`ProgressEvent`의 경험치 이벤트에 Loot를 함께 담아 한 번에 지급한다. 파일 잠금 복구에는 추첨 결과 자체를 보관하고 재추첨하지 않는다. 기존 정산 ID에 드랍을 소급 지급하지 않는다. 이미 소유한 레시피는 추가 지급·알림·재화 전환 없이 유지한다. 재료 수량이 int 최대값을 넘으면 상한까지만 추가하고 결과 화면에는 실제 추가분을 표시한다.

### 장착과 전투 능력치

등록된 Equipment 아이템과 지정 슬롯이 일치하고 소지 수량이 있어야 장착할 수 있다. 슬롯당 하나이며 교체해도 기존 장비는 소지품에 남는다. 장착/해제도 후보 진행도를 저장한 뒤에만 반영하고, 저장 복구 중·전투 중에는 변경을 막는다. 사라진 콘텐츠의 저장 ID는 지우지 않으며 유효하지 않은 장착 참조는 능력치에 적용하지 않는다. 미등록 슬롯의 기존 장비도 해제는 가능하다.

전투 체력은 레벨 기본 체력+장착 장비 bonusHealth의 합(정수 상한 제한), 피해 감소는 damageReductionPercent의 합(최대 100%)이다. 보스 공격의 최종 피해는 `반올림(기본 피해 × 방어구 상성 배율 × (1 - 감소율/100))`, 회피 시 0이며 실제 적용 피해를 표시한다. 100% 감소는 피해 0이다. 전투 시작 시 복사하므로 진행 중 장비 에셋 수정이 현재 체력/피해를 바꾸지 않는다.

### 속성 상성 정책과 교체 지점

- 공격/방어 속성 종류는 `ElementDefinition` 에셋으로 정하며 코드의 enum에 고정하지 않는다. 카탈로그 `relations`는 공격→방어의 방향별 관계다. 반대 방향은 자동 추정하지 않는다. strong=true는 `strongMultiplier`(현재 1.5), false는 `weakMultiplier`(현재 0.5)를 사용한다. 속성 없음·관계 미등록·빈 상성표는 1배다.
- `armorElementAggregation=Average`가 현재 기본값이다. 등록된 모든 장비 슬롯의 배율을 평균하며 빈 슬롯·무속성 장비도 1배로 분모에 포함한다. 1.5 / 0.5 / 1이면 최종 1배다. 슬롯이 없으면 1배다.
- `WeightedAverage`로 바꾸면 각 슬롯의 `elementWeight`를 사용한다. `(배율 × 가중치)의 합 / 가중치 합`이며, 빈 슬롯에도 원래 가중치를 적용한다. 가중치 0인 슬롯은 제외하고 전체 가중치가 0이면 1배다. Average 모드에서는 가중치를 무시한다.
- `MonsterEntry.element`/`BossStage.element`는 몬스터의 방어 속성과 기본 공격 속성이다. `MonsterAttackRule.elementId`로 공격 패턴별 속성을 재지정할 수 있다. 마법은 `AttackSpellDefinition.elementId`를 사용한다.
- 마법 피해는 `반올림(마법 기본 피해 × 부위 배율 × 마법→몬스터 상성)`이다. 부위·상성·방어 보정을 모두 곱한 뒤 한 번만 반올림한다(0.5는 큰 쪽). 빗나감/회피는 0, 정수 상한을 넘는 피해는 상한까지만 적용한다.
- 제품 연결은 `SignalHunterCatalog.BattleElementsFor`, 순수 계산/합산 정책은 `BattleElements`에 있다. 슬롯 목록·장비 속성·상성표·정책·몬스터 속성을 전투 시작에 복사한다. 새 합산 방식이 필요하면 이 정책을 확장하면 되며 전투 턴 처리나 저장 구조를 바꿀 필요가 없다. 기존 두더지 게임은 연결 콜백이 없어 중립 계산을 유지한다.

이번에는 속성 종류·상성 관계를 새로 확정하거나 바꾸지 않았다. 기존 임시 상성표는 유지했고 시스템의 기본 합산 방식만 Average로 명시 저장했다.

새 공격 종류의 실행 로직은 아직 정의하지 않았다. 현재 참참참 패턴은 기존 필드로 서로 다른 피해·방향·타이밍을 설정할 수 있다. 2단계 보스는 임시로 두 패턴을 쓴다: `quick` 빠른 참참참(피해 20, 예고 1.2초, 가중치 2)과 `slam` 내려찍기(피해 45, 예고 2.2초, 좌우 편중, 가중치 1). 1단계는 기존 한 패턴(피해 25, 예고 1.8초)이다.

`attackPresentations`는 보스가 해당 공격을 예고하기 시작할 때 재생한다(`BossBattleController.PlayAttackPresentation`). Animator에 선언된 트리거만 설정하고, 이펙트 프리팹은 전투 루트 아래에 만들어 공격이 끝나 플레이어 턴으로 돌아오면 제거하며, 음원은 한 번 재생한다. 항목이 없거나 값이 비어 있으면 건너뛴다. 출시 데이터에는 아직 연출 에셋이 없어 목록이 비어 있다.

### 보유·장착 저장 형식

`PlayerProgressData.inventory` (`PlayerInventoryData`):

- `materials[] { id, quantity }`: 재료 ID별 수량.
- `items[] { id, quantity }`: 소모품/장비 ID별 수량. 장비 개별 옵션·강화 인스턴스는 이번 범위 밖이다.
- `equipped[] { slotId, itemId }`: 슬롯별 현재 장비. 장착품도 전체 소지 수량에 포함된다.

각 수량은 양수이며 0은 항목 제거로 표현한다. 재료/아이템 각각의 목록에서 ID 중복을 금지한다. 장착 슬롯은 중복될 수 없고, 소유한 개수보다 많이 장착할 수 없다. `InventoryReferenceErrors`는 저장 ID의 등록 여부와 슬롯·장비 종류 일치를 확인한다. 콘텐츠 목록에서 빠진 ID는 저장 파일에서 자동 삭제하지 않는다.

획득 레시피는 기존 `knownRecipeIds`, 제작 습득 마법은 `craftedSpellIds`를 쓴다. 제작 비용 차감·결과 지급·`craft:<operationId>` 중복 방지 기록을 하나의 진행도 스냅샷으로 저장한다. `CraftRecipe`는 Unity 에셋에서 복사한 ID·수량·비용으로 소유/잔액/재료/출력 수량 한도를 검증한다. `ProgressStore.TryCraft`는 후보 복사본을 저장한 후에만 Player를 교체한다. 읽기 복구/미저장 보상이 있으면 제작을 막고, 쓰기 실패한 제작은 자동 재생하지 않는다. 레시피는 소모하지 않으며 이미 습득한 마법은 다시 제작할 수 없다. 인벤토리는 실제 수량을 표시한다.

제작한 소모품은 몰이에서 그대로 쓴다. `SignalHunterApp.HuntSupplies`가 라운드를 만들 때 보유 소모품으로 몰이 인벤토리를 채우고, 사용은 `use:<roundId>:<guid>` ID의 `ItemUse` 이벤트로 보상과 같은 저장·대기·재시도 경로를 탄다. `startingRecipes`는 저장 쓰기 없이 알려진 것으로 취급하고 다음 일반 저장에 함께 기록한다. 새 콘텐츠를 채울 때 카탈로그에 슬롯·속성·재료·아이템·제작법·드랍표를 등록하면 같은 드랍/제작/장착/상성 시스템을 사용한다. 이번에는 새 콘텐츠나 상성 관계를 추가하지 않았다.

입력 순서는 **속성·슬롯·재료 → 아이템·마법 → 제작법 → 몬스터·보스 드랍표와 프로필 → 카탈로그 등록**이다. Unity Create 메뉴의 `Signal Hunter/Equipment Slot` 등으로 개별 에셋을 만들 수 있다.

## 검증

`VerifySignalProgress.Core/Runtime`은 임시 폴더를 사용한다. Runtime은 실제 몰이 시작·포획 전투·보스 완료·재도전·앱 복구 틱을 거친다. `VerificationScope`는 일반 회귀 검증 중 Signal Hunter 보상/횟수/선택/필터를 억제하고 원복한다. 제품 연결 검증만 임시 ProgressStore를 연결하고 억제를 해제한다.

`VerifySignalContentSchema.Core`는 `SignalCore` 묶음에 포함된다. 실제 콘텐츠를 수정하지 않는 임시 에셋과 Temp 저장소로 신규 스키마, 잘못된 참조/수량 거부, 이전 저장 이관, 저장 왕복과 잠금 복구를 검사한다.

`VerifySignalEconomy.Core/Runtime`은 AP·BP 새 판 소비, 경험치/골드 동시 지급과 중복 방지, v1/v2/v3→v4 이관, 읽기/쓰기 실패 복구, 에셋 보상 스냅샷, 실패·포기 보상 0, 제작 비용 표시를 검증한다. Runtime은 실제 앱 진입/포획 전투/보스 재도전을 실행하고 화면을 캡처한다. `SignalCore`/`SignalRuntime` 묶음에 포함된다.

실기기 AR 추적·손 마스크·성능과 Android 저장 복구는 Fold4/S25 Ultra에서 별도 확인해야 한다.

`VerifySignalCrafting.Core/Runtime`은 부족 조건·소유·중복 요청·수량 한도·저장 실패 무차감·복구 후 명시 재시도·재접속 유지, 앱의 아이템/장비/마법 제작 및 실제 전투 콤보 해금을 검사한다. 각 Signal 묶음에 포함되며 테스트 소지품과 제작법은 임시 저장소/에셋에만 만든다.

`VerifySignalLootEquipment.Core/Runtime`은 확률/수량 경계·보상 스냅샷·중복 및 잠금 복구, 드랍→제작→장착→실제 보스 피격 흐름, 잘못된 슬롯·미소유 장비 거부, 장착 저장 실패·교체·해제·재접속·보너스 합산을 검증한다. 임시 슬롯과 장비를 사용한다.

`VerifySignalElements.Core/Runtime`은 방향별 상성·빈 슬롯·무속성·평균/가중 평균·한 번의 반올림·전투 스냅샷·공격 패턴 속성 재지정·포획 전투/보스전 피해 적용을 검사한다. 상성표와 장비는 임시 에셋을 사용한다.
