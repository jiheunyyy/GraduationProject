# 미사용 파일 정리 — 2026-11-06

## 확인 후 제거한 항목

- Unity 에셋 8개와 해당 메타/폴더: 사용을 중단한 grass_leafs·mushroom_tan 장식의 프리팹·모델·재질, Burrow darkness 재질. AssetDatabase 전체 Assets 의존성 검사에서 삭제 집합 밖 참조 0개. 현재 장식 구성 도구에서도 두 장식이 제외된 것을 확인했다.
- AgentScripts/Archive의 파일 8개: Track A/B 설정 도구, 완료된 크기·센서·배치 조정 및 폴더 이동 스크립트/명세.
- Builds/Windows: 예전 Track A 실행 파일과 동반 데이터.
- Builds/Android: 옛 TrackB_ARSound.apk, Prototype_Integrated.zip, build-result.txt.
- .utmp/mediapipe: 설치·Gradle 검증용 임시 추출본과 중복 패키지. 현재 Packages/ThirdParty 패키지와 TGZ SHA-256이 동일하며 manifest는 Packages 쪽을 사용한다.

Unity 에셋은 AssetDatabase로 삭제했다. 나머지는 영구 삭제 명령이 자동 승인 정책에 차단되어 Windows 휴지통으로 옮겼다. 따라서 프로젝트 폴더 용량은 줄었지만 휴지통을 비우기 전에는 디스크 여유 공간이 그만큼 늘지 않는다.

## 보존한 항목과 이유

- 현재 게임 C#: 타입 참조와 씬·프리팹 연결을 확인했다. ScaledGui·VirtualMaterialTrial·FieldQualityState도 사용 중이다. 파일 단위 검사이며 모든 메서드의 도달 가능성을 증명하는 분석은 아니다.
- 검증·에디터·빌드 도구: 게임에서 직접 호출되지 않아도 개발에 사용한다.
- OBJ의 MTL: Unity 참조 목록에 안 보여도 모델 import에 필요할 수 있다.
- 이전 바이옴 텍스처: ApplyBiomeArt가 새 텍스처의 평균 밝기 보정 기준으로 읽는다.
- 앱 아이콘: PlayerSettings와 생성 도구에서 사용한다.
- Resources·XR·플러그인·라이선스: 동적 로딩 및 플랫폼 빌드 경로를 유지한다.
- ModelSources 원본·과거 문서·복구 자료: 현재 씬 미사용이 곧 폐기 가능을 의미하지 않는다.
- 현재 Android APK, Library, 현재 Temp와 UserSettings: 사용 가능한 빌드와 실행 중인 에디터 환경을 보존한다.

참조 후보를 다시 조회하는 명령:

```powershell
unity command run_script --file AgentScripts/Verification/AuditUnusedAssets.cs --entry AuditUnusedAssets.Run
```

이 명령의 결과는 삭제 목록이 아니다. 문자열 경로로 불러오는 에셋·프로젝트 설정·원본 변환 도구는 별도로 확인한다.

## 검증 결과

- Unity 컴파일 상태 정상(up_to_date).
- 바이옴 규칙 검사 4,146개 통과.
- 공통 전투 규칙 12개·Play 전투 연결 14개 통과.
- 손동작 검증 14개 통과. 현재 설치본으로 MediaPipe 네이티브 추론 Thumb_Up 확인.
- 프로젝트에서 약 945MiB 제거. 정리 후 전체 폴더는 약 11.33GiB. 휴지통 항목은 이 수치에 포함하지 않음.
- 실기기 테스트·APK 재빌드·커밋·푸시는 수행하지 않음.
