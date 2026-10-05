# 트랙 B — ARCore + 음향 탐지 실험

게임 요소 없이 **바닥에 고정한 소리를 실제 스마트폰과 이어폰으로 추적할 수 있는지** 검증합니다.
`Assets/Scenes/SampleScene.unity`를 복사해 만들며 원본은 수정하지 않습니다. 복사본의 기존 템플릿 UI/오브젝트 생성 기능은 비활성화하고, AR 세션·카메라·바닥 인식은 재사용합니다.
Unity 1유닛 = 1m입니다. 음원은 AR 앵커에 연결되며 AR/앵커 추적이 끊기면 음소거됩니다.

## Android 빌드
1. Unity에서 `TrackB_Main.unity`를 엽니다.
2. `File > Build Profiles`에서 Android를 활성화합니다. Android Build Support, SDK/NDK, OpenJDK가 필요합니다.
3. 상단 메뉴 **Mole Hunt > Build Track B Android APK**를 실행합니다.
4. `Builds/Android/TrackB_ARSound.apk`를 갤럭시 S25 Ultra에 설치해 실행하고 카메라 권한을 허용합니다.
   - USB 디버깅/ADB를 쓰는 경우: `adb install -r Builds/Android/TrackB_ARSound.apk`.
   - 이 메뉴는 트랙 B 씬만 APK에 넣으며 기존 공용 빌드 씬 목록은 바꾸지 않습니다.
   - APK 식별자는 `com.graduationproject.molehunt.arsound`입니다. Unity 템플릿 앱과 구분해 설치합니다.
   - 현재 Windows 빌드 도구에서 GameActivity의 prefab/CMake 배치 파일 실행 오류가 발생해, 빌드할 때만 Activity 진입점을 사용합니다. 빌드 후 원래 진입점·앱 식별자·preloaded assets·App Bundle 설정을 복원합니다. [Unity 공식 applicationEntry 문서](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityeditor/playersettings/android/applicationentry)
5. 스테레오 이어폰을 연결합니다. 소리 크기는 앱의 Volume으로 조절합니다.

2026-10-06: HRTF 포함 APK 빌드를 확인했습니다(약 37.7MiB). 이전에 폰에 설치한 기본 공간음향 버전은 자동으로 바뀌지 않으므로 새 APK를 재설치해야 합니다. 이번 HRTF 버전의 실기기 청음은 아직 미확인입니다.

## 폰에서 시연
1. 밝고 무늬가 있는 바닥을 천천히 비춰 `AR: SessionTracking`과 바닥 표시를 확인합니다.
2. 화면 중앙 십자선을 바닥에 맞춥니다. `Floor found at crosshair`가 뜨면 **Place sound**를 누릅니다.
3. **Marker: OFF**, **Planes: OFF**로 시각 힌트를 숨깁니다.
4. 폰을 좌우로 돌리거나 이동하며 소리를 추적합니다. 정확히 향할수록 커지고, 가까울수록 크게 들립니다.
5. **Measurements**로 거리(m), 수평 각도(deg), 추정 gain과 앵커 추적 상태를 확인합니다. 블라인드 평가에서는 꺼 둡니다.
6. **Move sound here**로 새 바닥 위치에 재배치하거나 **Clear source**로 지웁니다.

## 음향 비교
Audio 버튼으로 세 가지 모드를 순환합니다.
- **3D + directional**: HRTF 공간음향 + 폰 방향에 따른 음량. 기본 제안 방식입니다.
- **3D only**: 방향에 따른 추가 음량 변화 없이 공간음향·거리 감쇠만 적용합니다.
- **Directional mono**: 좌우 공간화 없이 폰 방향·거리에 따른 음량만 적용합니다.

**HRTF 버튼**으로 Steam Audio HRTF와 Unity 기본 패닝을 비교합니다. `3D only`에서 먼저 비교하면 추가 방향 음량의 영향을 분리할 수 있습니다. Directional mono에서는 HRTF 스위치와 무관하게 공간화를 끕니다. Measurements의 `HRTF active`는 플러그인 선택/음원 활성 설정이며 실제 지각 정확도의 측정값은 아닙니다.

Steam Audio 4.8.1의 기본 HRTF를 사용합니다. 앞뒤·고도 지각 성능은 실제 이어폰 실험으로 확인해야 합니다. 센서는 사용자의 귀 방향이 아니라 **폰 카메라의 방향**을 기준으로 합니다. 탐지 음량은 수평 방향을 사용하고, HRTF는 3D 상대 위치·방향을 사용합니다. 따라서 폰을 아래로 기울이면 탐지 음량과 별개로 공간음향의 방향 단서는 달라질 수 있습니다.

## 간단한 비교 실험
같은 공간에서 1m/2m/3m 거리와 0°/45°/90°/180° 방향을 비교합니다. 숨긴 음원을 찾기까지 걸린 시간, 사용자가 가리킨 방향 오차, 느낀 앞뒤 혼동을 기록하세요. 각 모드는 동일한 음량 설정으로 반복합니다. gain 표시는 계산 추정치이며 실제 이어폰 음압 측정값이 아닙니다.

## 다른 트랙과의 관계
트랙 A와 같은 `Shared/DirectionalBeacon`을 사용합니다. 나중에 A의 PC 카메라를 이 AR 카메라로, 굴의 고정 좌표를 AR 바닥 배치 좌표로 교체합니다. AR 배치·추적과 게임 규칙은 각각 유지합니다.
에디터의 XR Simulation은 화면/코드 확인용이며, Android 카메라·센서·이어폰의 실제 작동 검증을 대신하지 않습니다.

트랙 A에 PC 가상 장애물에 따른 경로 재계산이 있습니다. 트랙 B는 음향 검증에 집중하며 아직 게임/장애물 입력을 포함하지 않습니다. 통합할 때 AR로 얻은 장애물 바닥 점유 영역을 경로 탐색기에 연결합니다. 실제 물체 인식·추적은 추가 구현이 필요합니다.
