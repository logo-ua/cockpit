; What the installer copies. A new file needs two lines here: one to copy it and one to delete it
!macro PUT_FILES
  SetOutPath "$INSTDIR"
  !insertmacro PUT "PanelPK.exe" "..\out\PanelPK.exe" 20
  !insertmacro PUT "PanelPK.exe.config" "..\src\PanelPK.exe.config" 20
  !insertmacro PUT "licenses.txt" "..\licenses.txt" 21
  !insertmacro PUT "Microsoft.Web.WebView2.Core.dll" "..\lib\Microsoft.Web.WebView2.Core.dll" 48
  !insertmacro PUT "Microsoft.Web.WebView2.WinForms.dll" "..\lib\Microsoft.Web.WebView2.WinForms.dll" 50
  !insertmacro PUT "WebView2Loader.dll" "..\lib\WebView2Loader.dll" 56
  SetOutPath "$INSTDIR\web"
  !insertmacro PUT "index.html" "..\web\index.html" 57
  !insertmacro PUT "panel.css" "..\web\panel.css" 57
  !insertmacro PUT "panel.js" "..\web\panel.js" 60
  !insertmacro PUT "words.js" "..\web\words.js" 61
  SetOutPath "$INSTDIR\web\fonts"
  !insertmacro PUT "OFL-Rubik.txt" "..\web\fonts\OFL-Rubik.txt" 61
  !insertmacro PUT "OFL.txt" "..\web\fonts\OFL.txt" 61
  !insertmacro PUT "exo2-cyrillic.woff2" "..\web\fonts\exo2-cyrillic.woff2" 62
  !insertmacro PUT "exo2-latin-ext.woff2" "..\web\fonts\exo2-latin-ext.woff2" 63
  !insertmacro PUT "exo2-latin.woff2" "..\web\fonts\exo2-latin.woff2" 65
  !insertmacro PUT "rubik-hebrew.woff2" "..\web\fonts\rubik-hebrew.woff2" 65
  SetOutPath "$INSTDIR\web\settings"
  !insertmacro PUT "index.html" "..\web\settings\index.html" 65
  SetOutPath "$INSTDIR\web\settings\assets"
  !insertmacro PUT "exo-2-cyrillic-wght-normal-NSmQvD7c.woff2" "..\web\settings\assets\exo-2-cyrillic-wght-normal-NSmQvD7c.woff2" 66
  !insertmacro PUT "exo-2-latin-ext-wght-normal-DrAMwSaa.woff2" "..\web\settings\assets\exo-2-latin-ext-wght-normal-DrAMwSaa.woff2" 67
  !insertmacro PUT "exo-2-latin-wght-normal-BoodCye0.woff2" "..\web\settings\assets\exo-2-latin-wght-normal-BoodCye0.woff2" 69
  !insertmacro PUT "icon-BdfFwIfC.svg" "..\web\settings\assets\icon-BdfFwIfC.svg" 69
  !insertmacro PUT "index-DX9E3j44.js" "..\web\settings\assets\index-DX9E3j44.js" 73
  !insertmacro PUT "index-XGm2aoqR.css" "..\web\settings\assets\index-XGm2aoqR.css" 74
  !insertmacro PUT "rubik-hebrew-wght-normal-CK6MsRSw.woff2" "..\web\settings\assets\rubik-hebrew-wght-normal-CK6MsRSw.woff2" 74
!macroend
!macro DROP_FILES
  !insertmacro DROP "$INSTDIR\PanelPK.exe"
  !insertmacro DROP "$INSTDIR\PanelPK.exe.config"
  !insertmacro DROP "$INSTDIR\licenses.txt"
  !insertmacro DROP "$INSTDIR\Microsoft.Web.WebView2.Core.dll"
  !insertmacro DROP "$INSTDIR\Microsoft.Web.WebView2.WinForms.dll"
  !insertmacro DROP "$INSTDIR\WebView2Loader.dll"
  !insertmacro DROP "$INSTDIR\web\index.html"
  !insertmacro DROP "$INSTDIR\web\panel.css"
  !insertmacro DROP "$INSTDIR\web\panel.js"
  !insertmacro DROP "$INSTDIR\web\words.js"
  !insertmacro DROP "$INSTDIR\web\fonts\OFL-Rubik.txt"
  !insertmacro DROP "$INSTDIR\web\fonts\OFL.txt"
  !insertmacro DROP "$INSTDIR\web\fonts\exo2-cyrillic.woff2"
  !insertmacro DROP "$INSTDIR\web\fonts\exo2-latin-ext.woff2"
  !insertmacro DROP "$INSTDIR\web\fonts\exo2-latin.woff2"
  !insertmacro DROP "$INSTDIR\web\fonts\rubik-hebrew.woff2"
  !insertmacro DROP "$INSTDIR\web\settings\index.html"
  !insertmacro DROP "$INSTDIR\web\settings\assets\exo-2-cyrillic-wght-normal-NSmQvD7c.woff2"
  !insertmacro DROP "$INSTDIR\web\settings\assets\exo-2-latin-ext-wght-normal-DrAMwSaa.woff2"
  !insertmacro DROP "$INSTDIR\web\settings\assets\exo-2-latin-wght-normal-BoodCye0.woff2"
  !insertmacro DROP "$INSTDIR\web\settings\assets\icon-BdfFwIfC.svg"
  !insertmacro DROP "$INSTDIR\web\settings\assets\index-DX9E3j44.js"
  !insertmacro DROP "$INSTDIR\web\settings\assets\index-XGm2aoqR.css"
  !insertmacro DROP "$INSTDIR\web\settings\assets\rubik-hebrew-wght-normal-CK6MsRSw.woff2"
  RMDir "$INSTDIR\web\settings\assets"
  RMDir "$INSTDIR\web\settings"
  RMDir "$INSTDIR\web\fonts"
  RMDir "$INSTDIR\web"
!macroend
