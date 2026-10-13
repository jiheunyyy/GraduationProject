# 5단계 구현 기록 — 2026-10-14

## 구현

공식 ARCameraManager API를 사용해 지원 확인, On 요청/확인, 짧은 유지, Off 요청/확인을 연결했다. 시간 초과/예외/장치 연결 상실은 소등 처리로 전환하며 Off 확인 전 추가 점등을 막는다. 시간은 비배율 절대 시간으로 계산한다. 앱 포커스·일시정지·비활성·새 판에서는 소등을 요청하고 오래된 점등을 재생하지 않는다.

실제 손전등은 Bootstrap 오브젝트에 있어 추적 상실로 boardRoot가 꺼져도 처리된다. 하드웨어 결과는 기존 HuntRound의 빛 소비·중앙/거리 판정·숨 60% 회복을 변경하지 않는다. 실제 LED 요청과 화면 효과는 소비 증가를 관찰해 전달한다. 진단 버튼은 게임 횟수를 소비하지 않는다.

휴대폰 시험 화면에 실제 LED/화면 효과 방식 전환, 짧은 점등/2초 점등/즉시 끄기/화면 번쩍임 버튼, CAMERA 권한·AR 상태·지원·requested/current·지연·오류를 표시했다. 4단계 입력 시험은 별도 보기로 유지한다. 폰 중앙 조준 표시와 화면 효과를 추가하고 게임 빛 버튼을 오른쪽 아래로 이동했다. PC도 공통 화면 효과를 사용한다.

## 파일

신규(대응 meta 포함):

- `Scripts/Core/TorchPulse.cs`: 장치와 분리된 점등/소등 상태 머신과 ITorchDevice.
- `Scripts/Output/PrototypeTorchOutput.cs`: AR Foundation 장치, 공통 소비 연결, 화면 효과 및 수명 관리.
- `Editor/TorchVerification.cs`: 상태 머신/Play 연결 검사와 설정 저장.
- `Documentation/Stage5-PhoneTest.md`: 폰 절차와 결과 양식.
- `Documentation/Stage5-TorchPreview.png`: Editor에서 확인한 폰 UI이며 실제 하드웨어 화면이 아니다.
- `Documentation/Stage5-Report.md`: 이 기록.

수정:

- `Scripts/PrototypeBootstrap.cs`: 공식 출력 연결·게임 이벤트 소비·새 판 정리.
- `Scripts/PrototypeSettings.cs`, `Settings/PrototypeSettings.asset`: 펄스 0.25초/확인 점등 2초/확인 제한시간 1초/화면 효과 0.12초와 화면 전용 설정.
- `Scripts/Output/PhoneTestHud.cs`, `PrototypeHud.cs`: 진단/폰 조준/공통 화면 효과.
- `Editor/PrototypeAndroidBuild.cs`: 5단계 APK 출력과 메뉴.
- `README.md`: 5단계 시험 안내.

4단계 미커밋 작업과 설계서는 보존한다.

## 검사

| 검사 | 통과 |
|---|---:|
| 손전등 상태 머신: 지연·자동 소등·미지원·시간 초과·장치 상실·중복/예외 | 19 |
| 실제 Play: 빛 소비와 화면 효과 연결·새 판 정리·진단 비용 0 | 3 |
| 기존 한 판/빛/결과 | 25 |
| 기존 입력 센서 규칙 | 19 |
| 합계 | 66 |

C# 컴파일 오류와 검사 중 Console 오류 없음. UI를 캡처해 한국어 문구·버튼 배치를 확인했다. 가짜 장치 검사 및 PC Play 검증은 실제 LED 점등을 증명하지 않는다. 사용자 폰 시험이 필요하다.

Android APK 빌드 성공, BuildReport 오류 0개. 파일은 `Builds/Android/Prototype_Stage5.apk`, 실제 크기는 52,496,174바이트(약 50.1MiB)다. APK v2 서명을 확인했고 앱 ID·ARM64·minSdk 34·targetSdk 36·CAMERA/RECORD_AUDIO 권한을 확인했다. 별도 손전등 권한은 추가하지 않았다. 기존 ARCore Depth 필수 설정은 유지했다. USB 연결 기기가 없어 실제 LED/AR 추적은 사용자 시험 대상이다.
SHA-256: `4F272DE60FB8EC4DE7D4232D667F9A8C71A1EEEC8A62D3FDE5D5FA6FF1308EA2`.
빌드 후 PC용 StandaloneWindows64 대상으로 복원하고 Play를 종료했다. Unity가 빌드 중 자동 변경한 공용 설정을 복원했으며 최종 소스 변경은 Prototype 폴더에만 있다. Git 커밋·푸시는 하지 않았다.

## 다음 단계

사용자 폰의 LED·소등·AR 추적 결과를 먼저 받고, 실제 손전등/화면 효과의 기본 연출을 사용자에게 물어 확정한다. 6단계의 깊이 인식 확인은 조사·판정 설계에 아스트라·미디엄, 확정된 시험 화면·APK 작업에 솔·라이트를 추천한다. 이번 작업에서 6단계는 진행하지 않는다.
