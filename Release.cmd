@echo off
setlocal

REM 1. Publicar em Release (x64): .NET framework-dependent e Windows App SDK self-contained
if exist Gravador\bin\Publicar rmdir /s /q Gravador\bin\Publicar
dotnet publish Gravador\Gravador.csproj -c Release -r win-x64 --self-contained false -p:Platform=x64 -o Gravador\bin\Publicar
if errorlevel 1 (
    echo Erro ao publicar o projeto.
    pause
    exit /b 1
)

REM 2. Excluir o arquivo do instalador anterior, se existir
if exist Gravador\Instalador\Gravador-*.exe (
    del /f /q Gravador\Instalador\Gravador-*.exe
)

REM 3. Buildar o instalador com o Inno Setup
iscc Gravador\Instalador\Instalador.iss
if errorlevel 1 (
    echo Erro ao gerar o instalador.
    pause
    exit /b 1
)

echo Processo concluido com sucesso.
endlocal
pause
