# 몬스터 전투 데이터

몬스터 기본 정보는 `Assets/_Project/Prototype/Settings/Combat/Monsters/MoleBoss.asset`, 보스 전투 설정은 그 에셋이 참조하는 `Profiles/MoleBossCombat.asset`에서 편집한다. 몰이 프로필은 별도 선택 사항이다. [일반몹·보스 공통 전투 구조](Shared-Monster-Combat.md)를 참고한다. `PrototypeSettings.asset`의 Test Boss 참조가 시험할 몬스터를 선택한다.

| 설정 | 용도 |
|---|---|
| 기본 정보의 Id / Display Name / Prefab / Portrait Prefab | 몬스터 식별자·표시 이름·기본 모델·초상화 모델 |
| Combat Profile의 Prefab | 실제 전투 모델. 부위 Renderer 경로도 이 모델을 기준으로 지정 |
| Health | 몬스터 최대 HP |
| Height / Spawn Distance / Camera Height Offset | 실제 메시 기준 높이·카메라 앞 거리·카메라 아래 발 배치 거리(m) |
| Parts | 머리·몸통·손·발의 피해 배율과 다음 반격 차단 여부 |
| Surfaces | 모델 루트 기준 Renderer 경로와 명중 부위. 이름 부분 문자열로 추정하지 않음 |
| Split Head / Head Height Fraction | 머리와 몸통이 합쳐진 메시에서 전체 표면 높이로 머리를 나누는 옵션. 별도 머리 메시라면 Head를 직접 지정 |
| Attacks | 반격 패턴 목록. 패턴별 이름·방식·피해·선택 가중치·준비 시간·결과 시간·회피 각도·좌/중/우 가중치 |
| Interrupted Seconds | 부위 타격으로 반격이 차단됐을 때 결과 표시 시간 |
| Movement | 이동 사용 여부·방향별 진폭과 속도·회전·팔 본 경로와 회전. 속도는 사인 함수의 각속도(rad/s) |
| Hit Color / Hit Flash Seconds | 피격 강조 색과 시간 |
| Surface Refresh Seconds | 조준용 메시 갱신 간격. 발사 순간에는 항상 최신 자세로 검사 |

플레이어 HP·최대 콤보·플레이어 공격 결과 시간은 `PrototypeSettings.playerBattle`에 남는다. 마법 이름·입력 조합·기본 피해는 별도 [기술 에셋](Attack-Spell-Assets.md)에서 관리한다.

## 몬스터 추가

1. Project 창에서 Create → Mole Hunt → Combat → Monster를 선택하거나 기존 에셋을 복제한다.
2. 고유 ID·이름·모델을 지정하고 별도의 Combat Profile 에셋을 만들어 연결한다. 체력·배치·부위·공격·움직임은 이 프로필에서 설정한다.
3. 모든 Renderer를 Surfaces에 등록한다. SkinnedMeshRenderer와 MeshFilter가 있는 일반 메시를 지원한다. 같은 경로를 중복 등록하지 않는다.
4. 팔을 움직일 경우 모델 루트에서 해당 본까지의 경로를 지정한다. 팔 경로를 비워 두면 몸 움직임만 적용한다. 두더지 전용 기본 자세 보정은 다른 모델에서 끌 수 있다.
5. PrototypeSettings의 Test Boss를 새 에셋으로 바꾸고 보스전을 시작한다.

Inspector에서 누락된 모델·부위·표면 경로·공격 설정 오류를 확인한다. 잘못된 데이터는 전투 시작 전에 차단한다. 시작 시 데이터 복사본을 사용하므로 진행 중인 전투에 편집 내용이 섞이지 않는다. 기존 단계 없는 테스트 보스는 재도전하면 새 설정으로 모델과 전투를 다시 만든다. Signal Hunter 단계 보스는 입장 시 단계·보상·모델 복사본을 유지한다. Signal Hunter의 몰이 대상은 라운드 교체마다 새로 선택·복사하고 모델과 초상화를 다시 연결한다.

## 현재 구현 범위

공격 방식은 `CameraDirection`(참참참) 하나다. 같은 방식 안에서 피해·시간·각도·방향 확률이 다른 패턴은 데이터만 추가하면 된다. 돌진·투사체처럼 판정 자체가 다른 공격은 새 방식과 실행 코드를 추가해야 한다. 에셋의 이름만 바꿔 새 공격 알고리즘이 생기는 구조는 아니다.

움직임은 현재 이동·회전·팔 흔들기 조합이다. 추격 AI·애니메이션 상태 전환·부위별 HP·영구 부위 파괴는 아직 구현하지 않았다. 일반 포획 몬스터의 반격도 추가하지 않았다. 배치는 여전히 바닥 스캔 없이 카메라 높이 오프셋을 쓰는 시험용 방식이다.

## 검증

`AgentScripts/Verification/VerifyMonsterCombat.cs`의 Core와 Runtime에서 설정 변경의 피해·회피·공격 차단 반영, 잘못된 경로 차단, 진행 중 데이터 보존, 모델 크기·거리·움직임, 재도전 시 갱신을 검증한다. Runtime은 Unity Play mode에서 실행한다. 모바일 실기기 검증은 별도로 필요하다.

2026-11-06: Unity 컴파일 통과. 몬스터 데이터 12개·플레이 적용 8개, 기존 전투 규칙 55개·기술 에셋 18개·플레이 연결 18개·이동/UI 9개 검증 통과. 실제 메시 기준 크기 보정과 손·발 표면 연결을 확인했다. 실기기 테스트와 APK 빌드는 수행하지 않았다.
