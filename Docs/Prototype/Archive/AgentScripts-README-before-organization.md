# 개발용 도구

앱에서 실행되는 기능 코드는 `Assets/_Project`에 있고, 이 폴더는 개발 중 명시적으로 실행하는 도구를 담습니다. 트랙 A/B 전용 도구와 일회성 모델 연결 도구는 2026-10-22 정리 때 삭제했습니다.

```text
AgentScripts/
├─ Setup/
│  ├─ PrepareSounds.cs               효과음 mp3를 게임용 wav로 변환 (음량 맞춤, 반복음 크로스페이드); ApplyObjects = 오브젝트·바이옴·신호음
│  ├─ ApplyInteractiveObjects.cs     터치 오브젝트 모델 → 프리팹(크기 규칙·URP 머티리얼)·정의 에셋 10종·바이옴 4종·설정 연결
│  └─ ApplyBiomeTextures.cs          바이옴 타일 텍스처 원본 → 256 px 반복 타일, 바이옴 정의에 연결
├─ Export/
│  ├─ ExportDirtHole.py              흙 굴 원본을 FBX로 내보내기 (Blender)
│  ├─ ConvertGlbToObj.py             poly.pizza GLB를 OBJ/MTL로 변환 (외부 라이브러리 없음, 정적 메시)
│  └─ ConvertFlacToWav.py            FLAC 효과음을 44.1 kHz 모노 WAV로 변환 (pip: soundfile, numpy)
├─ Verification/
│  ├─ VerifyPrototypeModels.cs       통합 프로토타입의 모델 연결 (Play)
│  └─ RenderObjectPreviews.cs        오브젝트 프리팹을 PNG로 렌더 (Temp/ObjectPreviews, Play 불필요); RenderIcon = 앱 아이콘
└─ README.md
```

각 C# 파일은 독립적으로 컴파일됩니다. 프로젝트 루트에서 unity-cli로 실행하며, `Assets` 밖에 있어 게임 빌드에 포함되지 않습니다. 규칙 검증과 APK 빌드는 `Assets/_Project/Prototype/Editor/`에 있습니다.

```powershell
unity command run_script --file AgentScripts/Setup/PrepareSounds.cs --entry PrepareSounds.Apply
unity command run_script --file AgentScripts/Setup/PrepareSounds.cs --entry PrepareSounds.ApplyObjects   # ModelSources/오브젝트/Sounds → Audio/Objects
unity command run_script --file AgentScripts/Setup/ApplyInteractiveObjects.cs --entry ApplyInteractiveObjects.Apply
unity command run_script --file AgentScripts/Setup/ApplyBiomeTextures.cs --entry ApplyBiomeTextures.Apply
unity command run_script --file AgentScripts/Setup/ApplyRepresentativeArt.cs --entry ApplyRepresentativeArt.Before # 적용 전 촬영
unity command run_script --file AgentScripts/Setup/ApplyRepresentativeArt.cs --entry ApplyRepresentativeArt.Apply # 대표 소품 4종 외형만 수정
unity command run_script --file AgentScripts/Setup/ApplyRepresentativeArt.cs --entry ApplyRepresentativeArt.After # 적용 후 촬영
unity command run_script --file AgentScripts/Verification/RenderObjectPreviews.cs --entry RenderObjectPreviews.Render
unity command run_script --file AgentScripts/Verification/RenderObjectPreviews.cs --entry RenderObjectPreviews.RenderIcon
python -I AgentScripts/Export/ConvertGlbToObj.py <glb 폴더> <출력 폴더>
# 통합 프로토타입 Play 중:
unity command run_script --file AgentScripts/Verification/VerifyPrototypeModels.cs --entry VerifyPrototypeModels.Live
blender --background --disable-autoexec --python AgentScripts/Export/ExportDirtHole.py
```

`PrepareSounds.Apply`는 프로젝트 루트의 `효과음` 폴더 mp3를 읽어 `Assets/_Project/Prototype/Audio`에 wav로 저장합니다.

`VerifyPrototypeModels.Live`는 Play 중 실제 모델, AR 크기, 덫 방향, 추적 상태와 재시작 정리를 확인합니다. 모델은 `Assets/_Project/Prototype/Models`에 있습니다.

`ExportDirtHole.py`는 `ModelSources/두더지굴/dirt--hole/source/Dirt_Hole.glb`의 빨간 테두리를 유지하고 중앙 흙을 8조각으로 나눠 FBX로 내보냅니다. 결과는 `Assets/_Project/Prototype/Models/DirtHole`에 저장됩니다.

## 빌드

```powershell
# Android 대상: Builds/Android/Prototype_Integrated.apk, 결과는 Builds/Android/Prototype_Integrated-build.txt
unity command eval "return MoleHunt.Prototype.Editor.PrototypeAndroidBuild.Begin();"
```

## 통합 프로토타입 검증 (`Assets/_Project/Prototype/Editor/`)

에디터 어셈블리에 들어 있어 `unity command eval`로 바로 실행합니다. Play가 필요 없는 규칙 검사:

```powershell
unity command eval "return MoleHunt.Prototype.Editor.VoiceVerification.Run();"      # 음성 단어 유사도 판정
unity command eval "return MoleHunt.Prototype.Editor.DepthVerification.Run();"      # 깊이 좌표·높이 지도 변화 감지·장애물 승인
unity command eval "return MoleHunt.Prototype.Editor.FloorScanVerification.Run();"  # 바닥 격자·색 분류·굴 배치
unity command eval "return MoleHunt.Prototype.Editor.HapticVerification.Run();"     # 재질 패턴·거리 음량·진동 세기
unity command eval "return MoleHunt.Prototype.Editor.BehaviourVerification.Run();"  # 두더지 행동
unity command eval "return MoleHunt.Prototype.Editor.RoundVerification.Run();"      # 한 판 흐름
unity command eval "return MoleHunt.Prototype.Editor.TorchVerification.Run();"      # 빛 만회·손전등
unity command eval "return MoleHunt.Prototype.Editor.PrototypeVerification.Rules();" # 배치 검증은 게임 설정과 독립적인 고정 시험 시드를 사용해요.
unity command eval "return MoleHunt.Prototype.Editor.PrototypeVerification.Scene();" # Play 종료 상태
```

Play 중 검사(통합 씬): `VoiceVerification.Live()`, `HapticVerification.Live()`, `HapticVerification.BeginLiveDistance()` 후 `LiveDistanceStatus`, `PrototypeVerification.BeginLive()` 후 `LiveStatus()`, `DepthVerification.BeginLive()` 후 `LiveStatus`, `FloorScanVerification.BeginLive()` 후 `Status`, `OpeningVerification.CheckSkip()`. `PrototypeVerification.PhonePlayPreview()`는 휴대폰 플레이 화면을 디버그 표시와 함께 멈춰 보여 주는 촬영용 도구입니다.

## 에디터 멈춤 복구 기록

2026-10-05: `unity open`으로 실행하면 `Hold on` 및 Hub IPC 시간 초과가 반복되었습니다. 같은 Unity 6000.6.4f1 실행 파일을 Hub 옵션 없이 직접 열었을 때 에디터와 unity-cli 명령이 정상 동작했습니다. 정확한 근본 원인은 미확정입니다.

같은 증상이 다시 발생하면 저장하지 않은 작업을 확인한 후 Unity를 종료하고, 아래처럼 직접 실행할 수 있습니다. 이미 프로젝트가 열려 있을 때 중복 실행하지 마세요.

```powershell
Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList @('-projectPath', 'C:/GraduationProject') -WindowStyle Normal
```


## 대표 오브젝트 외형 비교

`ApplyRepresentativeArt`는 종·사과나무·채소 바구니·장식 돌 A의 재질 6개와 종 텍스처 임포트만 수정해요. 프리팹 크기·충돌·게임 정의는 수정하지 않아요. `ApplyInteractiveObjects.Apply`로 모델을 다시 만들었다면 그 뒤에 대표 외형을 다시 적용해요. `Before` → `Apply` → `After` 순서로 실행하면 `Logs/ArtReview/representatives-before.png`, `representatives-after.png`에 같은 구도·조명 비교를 저장해요. 각 소품은 보기 좋게 개별 확대하므로 서로의 실제 크기 비교용은 아니에요. `Before`를 다시 실행하면 기존 전 화면을 덮어쓰니 적용 전에만 실행해요.

렌더링 규칙 검증: `unity command eval "return MoleHunt.Prototype.Editor.FieldRenderingVerification.Run();"`

## 바이옴 질감 외형 비교

`ApplyBiomeArt`는 생성된 원본(`ModelSources/BiomeArt20261101`)을 256px 게임 텍스처로 변환해요. 기존 `biome_*.png`의 평균 밝기에 맞춘 뒤 `_cozy.png`로 저장하고 정의 에셋의 텍스처·반복 크기만 변경해요. 속도·배치 조건·장식은 유지해요. 8비트 양자화 오차를 분산 보정하고 임포트 후 밝기 오차 0.0005 이하를 검사해요. 밝기 재현성을 위해 비압축 RGB24, 밉맵, 미러 반복을 사용해요. 새 실시간 효과는 없고, 비압축 텍스처 메모리는 기존 압축 텍스처보다 늘어요.

```powershell
unity command run_script --file AgentScripts/Setup/ApplyBiomeArt.cs --entry ApplyBiomeArt.Before
unity command run_script --file AgentScripts/Setup/ApplyBiomeArt.cs --entry ApplyBiomeArt.Apply
unity command run_script --file AgentScripts/Setup/ApplyBiomeArt.cs --entry ApplyBiomeArt.After
unity command eval "return MoleHunt.Prototype.Editor.BiomeVerification.Run();"
unity command eval "return MoleHunt.Prototype.Editor.FieldRenderingVerification.Run();"
```

비교는 `Logs/ArtReview/biomes-before.png`, `biomes-after.png`에 저장해요. 90cm 정사각형에 실제 BiomeGround 셰이더와 정의의 반복 크기를 적용한 재질 비교이며, 실제 플레이 필드 배치 촬영은 아니에요. `Before`는 적용 전에만 실행해요. 이전 `ApplyBiomeTextures.Apply`는 원래 질감을 다시 연결하므로 새 외형을 유지하려면 그 뒤에 `ApplyBiomeArt.Apply`를 실행해요. 기존 질감은 복구·평균 밝기 기준으로 보존해요.

꽃밭만 수정할 때는 `unity command run_script --file AgentScripts/Setup/ApplyBiomeArt.cs --entry ApplyBiomeArt.ApplyFlower`를 실행해요. `ApplyBiomeArt.FlowerAfter`로 촬영하면 `Logs/ArtReview/flower-flower-revised.png`에 꽃밭 확대 이미지를 저장해요. 꽃밭 바닥에는 크림색·연분홍 꽃이 포함되며 기존 입체 꽃 장식도 유지해요.

## 장식·오브젝트 겹침 방지

`VisualFootprint`는 모델의 메시 경계와 로컬 변환으로 회전 방향에 안전한 바닥 반경을 계산해요. 오브젝트는 터치 범위·넘어지는 범위·종 흔들림·떨어진 먹이 범위도 확보해요. 오브젝트 간 간격은 기존 중심 간격과 두 반경+8cm 중 큰 값을 써요. 굴은 실제 표시 반경, 장애물은 실제 판정 반경을 사용해요.

장식은 최종 흔들어 놓은 좌표에서 자신의 크기까지 검사해요. 장식끼리는 가장자리 12cm 이상, 중심 30cm 이상을 확보해요. 바이옴별 면적 1㎡당 최대 4개(올림, 최대 12개), 전체 40개 상한이며, 자리가 없으면 생략해요. 다른 바이옴 장식과도 간격을 검사해요. 품질 단계는 안전하게 배치된 장식 중 일부만 숨겨요. 이 규칙은 필드 생성 시 가상 오브젝트·장식 배치에 적용되며 실제 사람이 옮기는 물체의 위치를 제어하지 않아요.

```powershell
unity command eval "return MoleHunt.Prototype.Editor.VisualSpacingVerification.Run();"
unity command eval "return MoleHunt.Prototype.Editor.StimulusVerification.Run();"
unity command eval "return MoleHunt.Prototype.Editor.FieldPreparationVerification.Run();"
unity command run_script --file AgentScripts/Verification/RenderFieldSpacing.cs --entry RenderFieldSpacing.After
```

`VisualSpacingVerification`은 폭이 넓고 중심이 치우친 모델, 루트 회전·크기, 넘어짐 범위, 20개 시드의 재현성과 겹침을 검사해요. `RenderFieldSpacing`은 고정된 6×5m 비교 필드에 실제 바이옴·오브젝트·굴 프리팹과 현 배치 코드를 사용해 촬영해요. 일반 플레이나 실기기 캡처는 아니에요. 수정 전 촬영은 `Logs/ArtReview/field-spacing-before.png`, 수정 후는 `field-spacing-after.png`에 있어요. 수정 후 촬영에서는 장식-장식, 장식-오브젝트/굴, 오브젝트-오브젝트 간격도 검사해요.

## 나머지 오브젝트 재질 통일

`ApplyRemainingObjectArt`는 대표 4종 기준을 소나무·참나무·벌통·미끼통·눈사람·허수아비·개구리·먹이 5종·장식 돌 B에 확장해요. 기존 재질 20개의 기본 색·매끄러움·금속성만 수정하고, 아틀라스 텍스처·프리팹·게임 정의는 유지해요. 대표 소품까지 복원하려면 모델 재생성 뒤 `ApplyRepresentativeArt.Apply`와 이 스크립트를 순서대로 실행해요.

```powershell
unity command run_script --file AgentScripts/Setup/ApplyRemainingObjectArt.cs --entry ApplyRemainingObjectArt.Before
unity command run_script --file AgentScripts/Setup/ApplyRemainingObjectArt.cs --entry ApplyRemainingObjectArt.Apply
unity command run_script --file AgentScripts/Setup/ApplyRemainingObjectArt.cs --entry ApplyRemainingObjectArt.After
```

`Logs/ArtReview/all-objects-before.png`와 `all-objects-after.png`는 같은 카메라·조명으로 촬영한 4×4 비교표예요. 소품별로 확대하므로 실제 크기 비율 비교용은 아니에요. 첫 줄은 종·바구니·눈사람·소나무, 둘째는 벌통·사과나무·개구리·미끼통, 셋째는 허수아비·참나무·당근·사과, 넷째는 솔방울·도토리·물고기·돌 B예요. `Before`는 기존 촬영을 덮어쓰지 않아요.

## 아이콘 비교

`unity command run_script --file AgentScripts/Verification/RenderIconReview.cs --entry RenderIconReview.Before`와 `RenderIconReview.After`로 `Logs/ArtReview/icons-before.png`, `icons-after.png`를 저장해요. 왼쪽부터 설정·마이크·체크·장애물·센서·상자이며 위에서부터 80/40/24 크기예요. Before는 변경 전에 실행해야 해요. `ui-icons-play.png`, `ui-icons-tools.png`는 Play 모드에서 게임 진행을 확인한 뒤 촬영용으로 멈추고 카메라와 임시 중립 바닥을 설정한 에디터 미리보기예요. 실기기 AR 촬영은 아니며 씬에는 저장하지 않아요.

망치 실루엣 비교: `unity command run_script --file AgentScripts/Verification/RenderHammerReview.cs --entry RenderHammerReview.After`로 `Logs/ArtReview/hammer-after.png`를 저장해요. 왼쪽 망치, 오른쪽 기존 톱니이며 위부터 80/40/24 크기예요. `Before`는 변경 전에만 실행해요. 실제 설치 제목은 32, 하단 버튼 안 망치는 약 35로 표시해요.

## 2026-11-01 리뷰 수정 회귀 검사

```powershell
unity command eval "return MoleHunt.Prototype.Editor.EventVerification.Run();"
unity command eval "return MoleHunt.Prototype.Editor.FieldRenderingVerification.Run();"
# Play 모드에서 실행해요.
unity command eval "return MoleHunt.Prototype.Editor.FieldRenderingVerification.Live();"
```

Event 검사는 놀람·탈진·수락된 새 유인으로 교체될 때의 종료 기록, 거절된 새 유인의 기존 유인 유지, 놀람 범위 밖 장애물 우회를 추가했어요. 기존 대본의 LureExpired 기대값은 1→2, Behaviour의 놀람 취소 기대값은 0→1(scared)로 바꿨어요. 목적지 선택과 난수 소비는 종료 기록에서 분리해요.

FieldRendering.Run은 누적 깊이 드리프트 거부·안정화 복구와 기본 renderScale 0.3/0.5/1.0의 단계별 경계값을 검사해요. Live는 그림자 수신 메시의 즉시 비활성·복구를 검사해요. 장식 밀도 제한 이후에도 품질별 가시성 차이를 검사할 수 있도록 시험 바닥을 0.3×0.3m에서 1.2×1.2m로 늘렸어요.

음성은 프레임 지연만으로 정상 발화를 버리지 않아요. 앱 백그라운드는 기존 세션 중지·generation 필터, 게임 전달은 현재 자세·게임 상태 검사로 처리해요. 열 API 예외 분리와 재시도는 Android 실기기 확인이 별도로 필요해요. LIGHT 복구 조건과 5초 진단 로그는 유지해요.

FieldRendering.Live는 품질 변경 전후 조명 방향·색·세기와 ambientProbe 보존, 초기화 전·메시 없음·조명 OFF·컴포넌트 비활성 상태도 검사해요. SetQuality는 수신 메시만 즉시 갱신하고 조명 보간은 기존 Apply 경로에 맡겨요.

## 스캔 조명 통계 잠금 — 측정 전용

실시간 제한 보정 실험은 교체했어요. 현재 조명은 고정 방향·흰색·defaultLightIntensity를 사용하며, 씬 주변광·초상화 조명은 바꾸지 않아요. 기존 그림자 품질 조절과 바닥 인식 보정은 유지해요. **밝기·색 보정은 모두 적용하지 않아요.**

AR 요청은 AmbientIntensity | AmbientColor예요. 스캔 중 추적이 유효할 때 averageBrightness(0~1, 0도 측정값으로 보존)와 colorCorrection의 RGB를 별도로 수집해요. 색공간 변환 없이 원본 통계만 기록해요. 최초 간격 0.2초, 최대 100개이고 상한에 도달하면 짝수 번째 표본을 보존하며 간격을 두 배로 늘려요. 동일/역행 timestampNs를 거르지만 이는 프레임 중복 방지이며 독립 조명 추정임을 보증하지 않아요. 타임스탬프가 없으면 시간 간격만 적용해요.

성공한 ConfirmShownBoard에서만 통계를 잠그며, 이후 새 표본과 중복 확정은 무시해요. 같은 스캔으로 뒤로 가기(Unfreeze)는 잠금만 해제해요. 재시도·재배치·바닥 높이 보정은 표본을 유지해요. 새 스캔·오프닝 복귀는 초기화해요. 확정 전 일시 정지가 30초 미만이면 표본을 유지하고, 이상이면 지워요. 복귀 후에는 2초간 수집을 보류해요. 잠금 후에는 일시 정지에도 유지해요. 30초·2초는 측정 전 초기 정책이에요.

항목별 표본 10개·수집 범위 2초 미만은 insufficient, 밝기 중앙값 0은 zero-median, IQR/median > 0.5는 high-spread, 색 중앙값의 어느 채널이든 1에서 25% 이상 벗어나면 out-of-neutral-range예요(코드 비교는 초과). 이 조건은 진단 분류일 뿐 적용 배율은 항상 1, 색은 흰색이에요. 상태는 Off/Default/Collecting/DefaultLocked로 표현해요. 보정 적용 상태는 아직 없어요.

`[FieldLighting] locked` 로그와 `[FieldPerformance]`는 요청/현재 모드·지원 여부·표본 수·시간 범위·중앙값·IQR·색 중앙값·중립 적용 사유를 남겨요. PC에서는 추정이 없어 기본 조명을 유지해요. 실제 AR 맵 확정 경로는 실기기 확인이 필요해요.

검사 명령은 기존 FieldRenderingVerification.Run/Live 및 TorchVerification.Run을 사용해요. 시간 주입을 통한 실제 프레임 처리→컴포넌트 잠금 검사, 수집/중복/추적/잠금/재개/장시간 정지/장기 스캔 상한/0·NaN·누락 처리 검사를 추가했어요. 기존 실시간 보정·timeout 검사는 제거했어요.

### 조명 측정 복귀와 바이옴 외곽 보완

`Pause(true) → Lock → Pause(false) → Unlock` 뒤에도 수집이 재개되도록 잠금 중 복귀에서 정지 플래그를 해제해요. 중복 복귀는 대기 시간을 연장하지 않으며, 잠금 값과 기존 표본은 유지해요. 측정 로그 숫자는 문화권과 무관하게 점 소수점을 사용해요. `FieldRenderingVerification.Run()`에 노출 재적응 대기·수집 재개·프랑스어 문화권 로그 검사를 추가했어요.

바이옴은 시드로 정한 회전·장축과 연속적인 노이즈를 사용해 덩어리를 만들어요. 배치 외곽은 3×3칸으로 침식·복원해 모든 칸에 충분한 폭의 받침이 있도록 해요. 십자형 정리는 본체에 붙은 폭 1~2칸 돌출부를 남겨 대각선 표시에서 화살촉처럼 보였으므로 교체했어요. 연결성, 굴/장애물 제외, 경로 통과 시간, 면적 상한은 정리된 영역으로 다시 검사해요. 4×4 영역은 배치에서 유지하고 보이는 모서리는 아래의 메시 처리로 다듬어요. 결과 영역이 달라져 새 맵의 일부 오브젝트 위치도 달라질 수 있어요.

`BiomeVerification.Run()`은 네 방향의 폭/깊이 1~2칸 돌출부 제거, 이전 늪 외곽의 좌측 두 칸·상단 끝 돌출 회귀, 연결성·영역 비확장·반복 정리 안정성을 검사해요. 20개 시드의 연결성과 설정된 패치 간격 검사도 추가했어요. 패치 간격을 표시하는 `MarkGap`에 잘못 들어갔던 십자 제한을 제거해 원래 설정 반경 전체를 보호해요.

`BiomeView.BuildSurfaceMesh`는 연속 계단의 돌출 칸을 대각선으로 깎아 연결해요. 표면은 원래 셀 안쪽에만 있고, 외곽 위치 차이는 최대 약 0.71칸이에요. 세 면 이상 노출된 좁은 끝/고립 칸은 절삭량을 줄여 유지해요. 판정용 `BiomeLayout`은 그대로이며, 질감 UV도 월드 좌표를 유지해요. `BiomeGround`는 대각선 경계에도 기존 흐림 폭을 적용해요. 장식 중심은 잘린 경계 안쪽으로 보정한 뒤 기존 굴/오브젝트/장식 간격 검사를 거쳐요. Run 검사는 사각형·연속 계단·구멍·폭 한 칸 띠·고립 칸의 삼각형 방향, 제외 영역 비침범, 남는 면적과 UV를 확인해요.

AR 카메라가 없는 PC에서는 진단 패널에 `기본 조명 · 측정 미지원`, 성능 로그에는 `Fixed/Default`를 표시해요. 조명을 끄면 `Off`로 표시하며, AR 카메라가 있는 기기의 측정/잠금 상태는 유지해요. Live 검사에 PC 표시 확인을 추가했어요.

검증 명령: `BiomeVerification.Run()`, `FieldRenderingVerification.Run()`, Play 모드의 `FieldRenderingVerification.Live()`, `VisualSpacingVerification.Run()`, `StimulusVerification.Run()`, `FieldPreparationVerification.Run()`을 기존 `unity command eval` 형식으로 실행해요. 실제 휴대폰 화면은 별도 확인이 필요해요.
