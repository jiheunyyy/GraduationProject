# 8단계 구현 보고

## 완료 범위와 남은 실측

실제 폰 바닥 스캔 입력, 작은 높이 차이 병합, 관측 칸 누적, 관측 면적에 따른 굴 배치 검사, 시작 시 범위 고정을 연결했습니다. PC 합성 바닥과 동일한 Core 게임 로직을 사용합니다. 가상 6구역 이동의 재질별 공간 소리 전환과 패턴 경계에서의 진동 전환을 준비했습니다.

**색 지도 게임 적용은 아직 연결하지 않았습니다.** 원래 요구한 ‘픽셀↔바닥 대응 확인·보고 후 색 지도 연결’ 순서를 지키기 위한 상태입니다. 사용자가 실기기 시험을 전체 구현 이후로 미뤘으므로, 이번에는 원본 영상·RGB·분류·바닥 표식을 비교하는 진단 APK까지 제공합니다. 실제 정렬과 방 사이 추적 안정성을 확인했다고 주장하지 않습니다. 여러 방 기능을 한 방으로 제한하는 결정도 하지 않았습니다.

## 구현

- `Scripts/Input/ArFloorScanner.cs`: AR 카메라 CPU 이미지와 Raw Depth/신뢰도 영상의 촬영 시각, 형식, 종횡비를 검사합니다. 신뢰도 192/255 이상, 기준 높이 ±5cm, 범위 3m 이내 표본을 기본값으로 사용합니다. 같은 칸이 서로 다른 깊이 프레임에서 2회 확인되어야 기록하며, 3×3 색 표본 차이가 큰 경계는 제외합니다. AR 평면 전체를 관측으로 채우지 않습니다. CPU 영상은 Dispose, 변환 버퍼는 매 프레임 해제하고 미리보기 Texture는 재사용합니다.
- `Scripts/Core/FloorMaterials.cs`: 채도→밝기→원형 색상 거리 분류와 가상 6구역 정의. 분류 결과는 이번 빌드에서 진단에만 사용합니다.
- `Scripts/Core/FloorGrid.cs`: 원본을 바꾸지 않는 가상 재질 복사 기능. 기존 Freeze의 면적·실제 거리 기반 이동 확장·불변 스냅샷을 재사용합니다.
- `Scripts/Output/FloorScanPanel.cs`: 실제 면적, 굴 배치 검사, 시작/고정, 재스캔, 관측/이동 지도, 픽셀 대응 비교, 패널 숨김, 가상 재질 시험.
- `Scripts/Output/VirtualMaterialTrial.cs`: 게임과 분리한 6구역 이동. 시험은 게임 진행을 멈추며 실제 AR 관측을 생성하지 않습니다.
- `Scripts/Output/PrototypeAudioOutput.cs`: 6종 모노 공간 소리, 기본 0.3초 혼합 전환, 추적/이동 중지 시 모든 이동음 중단. 설정의 Materials 클립만 교체하면 됩니다.
- `Scripts/Output/PrototypeHapticOutput.cs`: 게임과 가상 구역 시험이 같은 짧은 패턴 단위 출력 함수를 사용합니다.
- `Scripts/PrototypeBootstrap.cs`, `Input/ArInputAdapter.cs`, `Input/PhoneDepthInput.cs`, `Output/PhoneTestHud.cs`, `Output/DepthTestPanel.cs`: 폰의 가상 3×3m 바닥 제거, 빈 스캔 상태 처리, 기준점 재배치 방지, 시작 시 최신 관측으로 검사, 스캔 화면 진입.
- `Scripts/PrototypeSettings.cs`, `Settings/PrototypeSettings.asset`: 모든 새 스캔 수치를 기존 단일 설정 파일에 저장.
- `Editor/FloorScanVerification.cs`: 좌표·바닥·재질 및 실제 프레임 소리 검사.
- `Editor/PrototypeAndroidBuild.cs`: Stage8 APK 출력.
- `Documentation/Stage8-PhoneTest.md`, `Stage8-ScanPreview.png`, `Audio/README.md`, 루트 README: 시험 순서와 소리 교체 방법.

## 확인 결과

- 새 순수 로직 검사 22개: 낮은 관측/색 신뢰도 제외, 높이 경계, 중복 면적 방지, 여러 방 관측 합집합, 먼 미관측 공간 제외, 동결 독립성, 기본 흙, 가상 재질 원본 보존, 6색 분류, ARCore 행벡터 변환, 기준점 왕복, 투영 왕복.
- 실제 Play 검사 15개: 6재질 모노 소리 전환/가중치, 추적 손실 정지, 프레임 진행, 가상 시험의 실제 면적 오염 방지. 프레임 9,598회 진행을 확인했습니다.
- 기존 진동 출력 8개, 행동/경로 42개, 게임 흐름 25개: 통과.
- 합계 112개. 초기 소리 검사의 비동기 호출 타이밍 문제를 실제 프레임 대기 방식으로 수정한 뒤 통과했습니다. 최종 컴파일 오류 0, 최신 Play 콘솔 오류 0.
- 폰의 실제 인식률·좌표 오차·진동 감각·왕복 추적은 미실시입니다.

## 좌표 근거와 제한

설치된 ARCore 6.6.2의 `ARCoreBackground.shader`가 사용하는 `Row Vector * Matrix`와 동일하게 display matrix를 적용하고, 같은 프레임의 projection matrix로 깊이에서 카메라 점을 복원합니다. CPU RGB는 회전/반전 변환 없이 변환하며, 정규화 UV가 원본 영상과 깊이에 함께 적용됩니다. 종횡비가 다르거나 시간이 맞지 않는 프레임은 거부합니다. 이는 구현 근거이며 실기기 대응 검증을 대체하지 않습니다.

Unity 공식 문서: https://docs.unity.cn/Packages/com.unity.xr.arfoundation@6.2/manual/features/camera/display-matrix-format-and-derivation.html

보수적인 Raw Depth 조건으로 인해 기기/조명에 따라 면적 누적이 느릴 수 있습니다. 기본 범위는 기준점 각 축 ±20m이며, AR이 크게 재정렬되면 기존 관측 칸과 새 관측이 어긋날 수 있습니다. 마지막 실측에서 기록하고 조정합니다.

## 다음 단계

9단계 오프닝과 스캔→게임→결과 UI 정리. 추천은 **솔 · 미디엄**: 화면 작업이 중심이지만 현재 시험 화면들과 게임 상태를 연결해야 합니다. 단순 문구/배치 수정만 남으면 솔 · 라이트로 충분합니다. 이번 턴에는 9단계를 시작하지 않습니다.

## APK

- Build 결과: Succeeded, 오류 0.
- 파일: Builds/Android/Prototype_Stage8.apk
- 크기: 52,572,714 bytes (약 50.1 MiB).
- SHA-256: E5C65939F7C7A230AE358F38625B8B16555EAB3A6ECE0DF0E296612B11479C99
- APK v2 서명 검증 통과. Android 최소 API 34, 대상 API 36, ARM64, ARCore Depth, VIBRATE 확인.
- Play 종료, Editor 대상은 StandaloneWindows64로 복원. 기존 TrackA/TrackB/Shared 변경 없음. Git 커밋 없음.
