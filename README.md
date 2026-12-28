# PhotoTimeline

사진의 촬영 정보와 위치를 타임라인과 지도에서 확인하는 Windows 앱입니다.

## 빌드

.NET 10 SDK가 설치된 Windows에서 실행합니다.

```powershell
dotnet build .\PhotoTimeline.App.csproj -c Release
```

지도를 표시하려면 Microsoft Edge WebView2 Runtime과 인터넷 연결이 필요합니다. 지도는 Leaflet과 OpenStreetMap을 사용합니다.
