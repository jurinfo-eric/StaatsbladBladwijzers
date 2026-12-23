@echo off
setlocal
cd /d "%~dp0"
echo StaatsbladBladwijzers 1.0.1 - lokale testbuild. Publiceert niets op GitHub.
where dotnet >nul 2>nul || goto :missingsdk
if not exist "_controle" mkdir "_controle"
dotnet --info > "_controle\sdk.txt" 2>&1
echo Stap 1 van 3: pakketten ophalen en auditen...
dotnet restore StaatsbladBladwijzers.csproj > "_controle\restore.txt" 2>&1
if errorlevel 1 goto :failed
echo Stap 2 van 3: beveiligingsrapport...
dotnet list StaatsbladBladwijzers.csproj package --vulnerable --include-transitive --no-restore > "_controle\audit.txt" 2>&1
if errorlevel 1 goto :failed
dotnet list StaatsbladBladwijzers.csproj package --include-transitive --no-restore > "_controle\pakketten.txt" 2>&1
if errorlevel 1 goto :failed
echo Stap 3 van 3: test-EXE maken...
dotnet publish StaatsbladBladwijzers.csproj -c Release -r win-x64 --self-contained true --no-restore -o "_controle\publish" > "_controle\build.txt" 2>&1
if errorlevel 1 goto :failed
certutil -hashfile "_controle\publish\StaatsbladBladwijzers.exe" SHA256 > "_controle\sha256.txt"
if errorlevel 1 goto :failed
echo Licentiebestanden verzamelen uit lokale NuGet-cache...
powershell -NoProfile -Command "$ErrorActionPreference='Stop'; $a=Get-Content -Raw 'obj/project.assets.json' | ConvertFrom-Json; $roots=$a.packageFolders.PSObject.Properties.Name; $keys=@($a.libraries.PSObject.Properties.Name); foreach($f in $a.project.frameworks.PSObject.Properties.Value){foreach($d in $f.downloadDependencies){if($d.name){$v=$d.version.Trim('[',']').Split(',')[0].Trim(); $keys+=($d.name+'/'+$v)}}}; foreach($k in ($keys | Sort-Object -Unique)){ $rel=$k.ToLowerInvariant(); foreach($r in $roots){ $src=Join-Path $r $rel; if(Test-Path -LiteralPath $src){ foreach($item in (Get-ChildItem -LiteralPath $src -Recurse -File | Where-Object {$_.Name -match '(?i)license|notice|copying|copyright|\.nuspec$'})){ $sub=$item.FullName.Substring($src.Length).TrimStart('\'); $dest=Join-Path (Join-Path '_controle/notices' $rel) $sub; New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null; Copy-Item -LiteralPath $item.FullName -Destination $dest -Force }; break } } }" > "_controle\notices-log.txt" 2>&1
if errorlevel 1 goto :failed
echo Klaar. Dit is alleen een testbuild, nog NIET publiceren.
call :maakrapport
echo Bezorg alleen het ZIP-bestand _controle\CONTROLE-RESULTATEN.zip.
echo De nieuwe EXE staat in _controle\publish.
pause
exit /b 0
:missingsdk
echo .NET SDK ontbreekt. Installeer .NET 10 SDK via de officiele Microsoft-downloadpagina.
pause
exit /b 1
:failed
echo De controle of build kon niet worden afgerond. Publiceer niets.
call :maakrapport
echo Bezorg _controle\CONTROLE-RESULTATEN.zip of een schermafbeelding aan ChatGPT.
pause
exit /b 1

:maakrapport
powershell -NoProfile -Command "$files=@(Get-ChildItem -LiteralPath '_controle' -Filter '*.txt' -File | Select-Object -ExpandProperty FullName); if(Test-Path 'packages.lock.json'){$files+=(Resolve-Path 'packages.lock.json').Path}; if(Test-Path '_controle/notices'){$files+=(Resolve-Path '_controle/notices').Path}; if($files.Count){Compress-Archive -LiteralPath $files -DestinationPath '_controle/CONTROLE-RESULTATEN.zip' -Force}" 
exit /b
