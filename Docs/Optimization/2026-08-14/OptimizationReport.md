# Contar 전면 검사 및 최적화 보고서

- 측정일: 2026-08-14
- Unity: 6000.3.12f1
- 기준 커밋: `75f0c57` (`최적화 전 업데이트`)
- 방향: 균형형, 게임 규칙·화면·저장 진행도 유지

## 결론

최종 채택 상태에서 Editor 메인 스레드 평균은 0.1506ms에서 0.1379ms로 8.41%, P95는 0.2101ms에서 0.1781ms로 15.23% 감소했다. Unity used memory는 540.72MiB에서 384.80MiB로 28.83%, reserved memory는 898.64MiB에서 763.23MiB로 15.07% 감소했다.

Android clean APK는 91,070,073B에서 최종 82,243,073B로 8,827,000B(9.69%) 줄었다. 검증 중 Hint 효과를 Overlay Canvas 전용 UI mesh로 교체하고 미사용 world particle 에셋을 제거한 결과, 직전 clean APK보다도 149,436B(0.18%) 더 감소했다. 최초 최적화 후 clean build는 714.21초였고, 모든 실기기 수정 후 최종 clean build는 485.28초였다. clean build 시간은 각 1회 측정이며 Gradle·Addressables·OS 캐시 영향을 받으므로 시간 감소를 순수 코드 최적화 효과로만 단정하지 않는다.

최종 Unity 회귀 검사는 컴파일, 진행도 smoke test, 13개 스테이지 풀이, Tutorial UI, 에셋 설정 검사를 묶어 3회 연속 통과했다. Samsung SM-S936N 실기기에서도 Stage 1, 4~7, 12→13, 실제 테스트 보상형 광고, Hint 경로, 설정과 BGM 토글 및 Hint 효과 10분 안정성 검사를 완료했다.

## 정량 측정

### Editor 런타임(5회 반복)

| 지표 | 최적화 전 중앙값 | 최적화 후 중앙값 | 변화 | 판정 |
|---|---:|---:|---:|---|
| Main thread 평균 | 0.1506ms | 0.1379ms | -8.41% | 채택 |
| Main thread P95 | 0.2101ms | 0.1781ms | -15.23% | 채택 |
| Main thread P99 | 0.2956ms | 0.2379ms | -19.52% | 반복 범위가 겹쳐 보수적으로 참고 |
| GC 평균 | 3,930B/frame | 3,894B/frame | -36B, -0.92% | 편차 이내 |
| Used memory | 566,985,688B | 403,497,045B | -163,488,643B, -28.83% | 채택 |
| Reserved memory | 942,288,896B | 800,301,056B | -141,987,840B, -15.07% | 채택 |
| 맵 생성 평균 | 1.1556ms | 1.0651ms | -7.83% | 채택 |
| 맵 생성 P95 | 1.3210ms | 1.1660ms | -11.73% | 채택 |
| 퍼즐 솔버 평균 | 0.1808ms | 0.1898ms | +4.96% | 반복 범위가 겹치고 솔버 미변경, 측정 노이즈 |

상세 반복값·최솟·최댓값·표본 표준편차는 `runtime-profile-summary.csv`에 있다.

### Android 빌드

| 지표 | 최적화 전 | 최적화 후 | 변화 |
|---|---:|---:|---:|
| Clean build | 1,020.52s | 714.21s | -306.31s, -30.01% |
| 증분 build 중앙값 | 35.33s | 31.98s | -3.35s, -9.48% |
| 증분 build 표본 표준편차 | 1.50s | 3.34s | - |
| Clean APK | 91,070,073B (86.85MiB) | 82,392,509B (78.58MiB) | -8,677,564B, -9.53% |
| BuildReport total | 1,342,158,309B | 1,282,264,382B | -59,893,927B, -4.46% |
| 장면 압축/비압축 합계 | 17.8/47.2MiB | 14.9/38.1MiB | -2.9/-9.1MiB |

증분 APK는 Unity/Gradle 증분 정렬·서명 결과로 clean APK보다 커서 용량 비교에서 제외했다. 용량 비교의 기준은 clean APK이다. 반복 원본은 `build-profile-summary.csv`에 있다.

실기기 수정까지 포함한 최종 clean build는 485.28초, APK 82,243,073B(78.43MiB), BuildReport total 1,281,705,404B였다. 최초 기준 대비 APK는 9.69%, BuildReport total은 4.50% 감소했다. 최종 APK SHA-256은 `B5A942ABB6029E011B1C13F2B99A22A5A0A9401883B9AE4C46B2C4F287B3DFC0`다.

### 주요 패킹 에셋

| 에셋 | 전 | 후 | 변화 |
|---|---:|---:|---:|
| SwipeGestureHand | 6,299,820B | 1,054,988B | -5,244,832B, -83.25% |
| ResultPanel | 5,342,384B | 1,352,880B | -3,989,504B, -74.68% |
| TutorialPanel | 478,288B | 478,288B | 0B, 효과 없어 설정 원복 |

`Digitalt SDF.asset`은 최종 패킹 16,789,640B로 가장 크지만, 원본 폰트가 없고 기존 축소에서 글리프 손상 이력이 있어 변경하지 않았다. 전체 1,774개 패킹 항목은 `packed-asset-inventory.csv`에 있다.

## 채택한 변경

### 런타임 코드

- `MoveTile` 진입 때마다 실행되던 `FindFirstObjectByType<AudioService>()`를 제거하고 `MapGenerator`가 캐시한 서비스를 주입하도록 바꿔 타일 소비 경로의 반복 탐색을 제거했다.
- AdMob 메인 스레드 작업 큐에 `volatile` pending flag를 추가해 대부분의 빈 `Update` 프레임에서 lock을 획득하지 않게 했다. 플래그 갱신은 큐와 같은 lock 내부에서 수행해 enqueue/clear 경합을 막았다.
- `GameUIView` 결과 문구의 Localization argument 배열을 재사용하고 Tutorial RectTransform·Canvas·Camera 참조를 캐시했다.
- Overlay Canvas 뒤에 놓인 world ParticleSystem이 실기기에서 보이지 않던 Hint 효과를 하나의 `MaskableGraphic` UI mesh로 교체했다. 기존 `HintGlowMote.png`를 사용해 9개 mote를 한 draw 경로에서 재사용하며, 버튼 중심을 `TransformPoint`로 추적하고 raycast를 받지 않는다. 버튼 비활성·광고·결과·경로 표시 중에는 갱신과 표시를 중단한다.
- 배포 빌드에는 포함되지 않는 `DEVELOPMENT_BUILD && !UNITY_EDITOR` 전용 `OptimizationRuntimeProbe`를 추가했다. 120프레임 워밍 후 600프레임을 측정하며, 시나리오 종료 즉시 ProfilerRecorder를 dispose해 개발 빌드의 지속 메모리 비용도 막았다.

### 오디오·텍스처·렌더링

- 로비와 인게임 BGM을 Vorbis quality 0.8, Streaming, preload off로 변경했다. 기존 루프·크로스페이드·Mixer 증폭 로직은 유지했다.
- Swipe 손 이미지는 Android 1024/ASTC 4x4, ResultPanel은 2048/ASTC 4x4를 적용했다. 기준 해상도에서 사용 크기와 원본 해상도를 함께 검사했다.
- Android app icon 3개는 Unity가 결국 비압축을 강제하던 경고와 중복 변환을 제거하기 위해 platform override를 uncompressed로 명시했다.
- 인게임 Camera의 XR, target eye, occlusion culling과 로비 Camera의 XR을 비활성화했다. URP Adaptive Performance도 비활성화했다. 2D 고정 보드 장면에서 사용하지 않는 경로만 제거했다.

### 에셋·패키지

- SHA-256이 원본 `SettingPanel.png`과 완전히 같고 GUID 참조가 0건인 tracked 중복 `SettingPanel 1.png` 1,737,459B와 meta를 제거했다.
- 직접 패키지를 54개에서 27개, lock dependency를 71개에서 43개로 줄였다. 2D Animation/Aseprite/PSD/SpriteShape/Tilemap Extras, Collaborate, Multiplayer Center, Timeline, Visual Scripting과 미사용 내장 모듈을 참조·GUID·종속성·빌드 검사 후 제거했다.
- URP, Input System, Localization/Addressables, UGUI, Test Framework, AdMob, Firebase 의존성은 유지했다. Firebase·AdMob SDK 원본 소스는 수정하지 않았다.
- 소스 에셋은 기준 557개/408,084,180B에서 현재 물리 파일 559개/406,246,630B로 변경됐다. 파일 수에는 추가한 측정·회귀 스크립트와 Unity가 생성한 Addressables content state가 포함된다. 실기기에서 사용되지 않는 것으로 확인된 기존 Hint world particle prefab/material은 참조 0건 확인 후 제거했다. 전체 목록과 SHA-256은 `source-asset-inventory.csv`에 있다.

## 발견하고 수정한 문제

- Android 개발 APK가 이전 `StandaloneWindows64` Addressables Catalog를 포함해 기기에서 Locale가 null이 되는 실제 버그를 찾았다. Addressables를 player build마다 재생성하고, 프로파일러가 Android 활성 타깃을 보장한 후 build하도록 수정했다.
- 최종 APK ZIP을 직접 검사해 Android Localization bundle 4개와 mono scripts bundle 1개, Windows 항목 0개를 확인했다.
- `InGameScene` Result 한글 폰트의 삭제된 GUID를 현재 Pretendard SDF GUID로 교체했다.
- 에셋 정리 검사기가 삭제된 NotoSans 경로를 가리키던 문제를 Pretendard 경로로 교체했다.
- 기존 Hint world particle은 Overlay Canvas의 UI보다 뒤에서 렌더되어 실기기 캡처 6장이 픽셀 단위로 동일했다. UI mesh 방식으로 바꾼 뒤 연속 캡처의 hash가 모두 달라 실제 애니메이션과 버튼 중심 정렬을 확인했다.

## 검사 및 테스트

- Editor 프로파일: 전 5회, 후 5회.
- Android: clean 1회, 증분 3회씩 전후 수행.
- 최종 Unity 회귀 suite: 3/3 연속 통과.
- 13개 스테이지 솔버, Progress smoke test, Tutorial UI, Localization 한/영 문구, Spotlight mesh, Hint 버튼 중심 추적, 파티클 재생/파괴 참조, 힌트 경로 상하좌우 방향, BGM importer, Android 텍스처, Addressables build path를 자동 검사.
- Tutorial panel 레이아웃은 1080×1920, 1920×1080, 1080×2400 캔버스의 중앙·상단·좌우 가장자리 안전 영역을 계산 검증.
- 코드 전수 정적 검사: 런타임 48개, `var` 0건, `out _` 0건, TODO/FIXME 0건. Update/LateUpdate/FixedUpdate는 모두 조건부 상태 갱신이고 반복 오브젝트 검색은 없다.
- `git diff --check`: 오류 0건.

## 보류·거절한 후보

- `Digitalt SDF` 축소: 글리프 손상 위험으로 거절.
- TutorialPanel Android override: 패킹 효과 0B로 원복.
- 맵 풀링, 퍼즐 솔버 재작성: 현재 스케일에서 병목 아님.
- CameraFitter, Hint, Tutorial/Particle LateUpdate 추가 리팩터링: 실제 측정에서 병목이 확인되지 않아 보류.
- Renderer2D Depth/Stencil, HDR, 2D 광원/그림자, Film Grain 제거: 화면 비교 없이 안전하게 제거할 수 없어 보류.
- Render Scale·해상도 하향: 시각 품질 유지 원칙에 따라 거절.
- Firebase·AdMob SDK 소스 수정: 범위 외이며 업데이트 안전성을 위해 거절.

## 실기기 검증

테스트 기기는 Samsung SM-S936N, Android 16/API 36, Adreno 830, 물리 해상도 1440×3120이다.

| 지표 | 기준 APK | 최종 APK | 변화·판정 |
|---|---:|---:|---|
| Cold start 5회 | 중앙값 275ms, SD 18.97ms | 283ms, SD 4.45ms | +8ms, 기준 편차 이내 |
| Hot start 5회 | 중앙값 31ms, SD 1.58ms | 32ms, SD 1.82ms | +1ms, 편차 이내 |
| Stage 7 frame 600개 | - | 평균 16.6839ms, P95 16.6854ms, P99 16.6861ms | 60fps 안정 |
| Stage 7 main thread | - | 평균 16.6632ms, P95 17.1430ms | 프레임 budget 이내 |
| Stage 7 GPU frame | - | 평균 2.3608ms | 여유 있음 |
| Stage 7 GC | - | 평균 10B/frame, peak 5,258B | 누적 spike 없음 |
| Unity used/reserved | - | 346,745,811B / 490,272,256B | 참고값 |

- Stage 1은 260×260 손이 화면 중앙 `-300px → +300px`로 누름·드래그·놓기 동작을 반복했고, 오른쪽 실제 swipe만 튜토리얼을 완료하면서 첫 이동도 적용됐다.
- Stage 4는 가장 가까운 `+2 MoveTile` 뒤 `OddOnly` 출구로 패널이 이동했다. Stage 5 음수 MoveTile과 Stage 6 NumberObstacle도 정확한 타일을 가리켰고 Spotlight seam은 보이지 않았다.
- Stage 7은 Hint 버튼 사용 가능 상태에서만 UI 효과가 버튼 뒤에 정렬됐다. 확인창, 광고, 결과, 경로 표시 중에는 정지했다.
- Google 테스트 보상형 광고를 실제 재생해 reward(`coins=10`) 수신과 다음 광고 재로딩까지 확인했다.
- Hint 경로는 수평·수직 구간만 생성됐고 대각선 이동 효과는 재현되지 않았다.
- Stage 12를 실제 swipe 경로로 클리어한 뒤 `다음`으로 Stage 13이 로드됐다. 클릭 프레임에 `isDismissingResult`가 먼저 설정되어 진행도 갱신 중 버튼 문구를 `Last`로 다시 그리지 않으며, ResultPanel 회귀는 발생하지 않았다.
- 설정 화면 진입과 BGM off/on을 실행해 UI와 PlayerPrefs `contar.settings.musicEnabled=0 → 1`을 확인했다. 원격 자동 검사에서는 음량 상태와 재생 전환까지만 확인 가능하므로 실제 스피커에서의 주관적인 음질·크기는 사용자가 최종 청음할 항목이다.
- 모든 검사 후 앱 데이터를 초기화해 최종 APK를 다시 cold launch했다. Stage 1 새 사용자 로비가 정상 표시됐고 Unity error 로그는 0건이었다. 확인 후 테스트 앱 데이터는 다시 초기화했다.

Hint 효과를 켠 10분 동안 Android PSS는 717,544KB에서 731,050KB로 13,506KB(1.88%) 증가했다. 마지막 4분 증가는 약 3MB로 둔화됐고 particle/object 수의 선형 증가나 crash는 없었다. Thermal status는 0, throttling은 없었으며 마지막 AP/배터리/skin 온도는 각각 39.7°C/37.7°C/36.9°C였다.

중간 APK의 기기 검사에서 Windows Addressables 버그를 발견했고, 해당 측정값과 캡처는 `device-pre-addressables-fix-*`로 별도 보존하여 최종 성능 비교에서 제외했다.

## 출시 전 확인할 외부 설정

- UMP가 실제 AdMob App ID에 대해 publisher misconfiguration 경고를 반환했다. 광고 요청은 가능했고 테스트 광고도 정상 완료됐지만, 출시 전 AdMob 콘솔의 Privacy & messaging에서 해당 앱용 동의 form을 구성해야 한다.
- Android Localization build가 Android App Info 미설정 경고를 남긴다. 현재 locale bundle 로딩에는 문제가 없지만 출시 메타데이터는 Localization 설정에서 확인하는 것이 좋다.
- Google Mobile Ads의 RCS 진단 경로에서 선택적 `GoogleMobileAdsNative.Common` assembly를 찾지 못했다는 수집용 예외가 기록됐다. SDK가 이를 내부 처리했고 초기화·로드·reward는 모두 성공해 기능 차단 오류로 판정하지 않았다.

## 결과 파일

- `runtime-profile-summary.csv`: Editor 5회 전후 통계
- `build-profile-summary.csv`: clean/증분 빌드 전후 원본
- `source-asset-inventory.csv`: 소스 에셋 크기·SHA-256·tracked 여부
- `packed-asset-inventory.csv`: 최종 빌드 1,774개 패킹 항목
- `baseline-*.json`, `after-*.json`: 각 실행 원본 데이터
- `device-baseline-*`, `device-pre-addressables-fix-*`: 실기기 원본과 버그 재현 자료
- `device-final-runtime-probe.json`: 최종 Stage 7 600프레임 기기 측정
- `device-final-hint-stability.csv`: Hint 효과 10분 PSS/RSS/thermal 원본
- `device-verified-stage*`, `device-final-stage*`, `device-final-*.png`: 튜토리얼·광고·Hint·설정·Stage 12→13 캡처
- `final-device-clean.json`: 최종 clean build 시간·용량·BuildReport

## 후속 기록 — 같은 스테이지 빠른 재시작 (2026-12-03)

첫 진입과 다음 스테이지에서는 타일이 차례로 나타나는 0.8초 연출을 사용한다. 같은 스테이지에서 다시하기를 누르면 보드를 재생성한 뒤 타일과 플레이어가 원래 크기의 90%에서 100%로 동시에 커진다. 이 연출은 0.2초이며 플레이 중 다시하기와 실패 화면의 다시하기에 동일하게 적용된다.

Unity 6000.3.12f1 Play Mode에서 각 버튼의 클릭부터 입력 차단 해제까지 측정했다. 아래 값은 시나리오별 1회 관측값이다.

| 스테이지 | 플레이 중 다시하기 | 실패 후 다시하기 | 첫 스와이프 결과 (두 경로 공통) |
|---|---:|---:|---|
| 002 | 0.193초 | 0.219초 | 오른쪽 한 칸, 이동권 2 → 1 |
| 041 | 0.201초 | 0.221초 | 위로 한 칸, 이동권 26 → 25 |

네 경우 모두 입력 차단 해제를 확인한 첫 프레임에 스와이프 한 번으로 이동했다. 한국어·영어에서 홀수·짝수 출구 안내와 재시작 후 HUD 표시도 통과했다. Unity 메뉴의 `Tools > Contar > Validate Exit Condition Intro`에서 다시 검증할 수 있다. Android 실기기에서의 재시작 지연은 별도 측정이 필요하다.
