@echo off
echo Starting Portfolio Management System Dev Environment...
echo.

echo [1/3] Starting Backend (http://localhost:5031)...
start "Backend API" /D "D:\Project\Portfolio Management system\backend\PortfolioApp.API" dotnet run

echo [2/3] Starting CAS Parser Service (http://localhost:8001)...
start "CAS Parser" /D "D:\Project\Portfolio Management system\cas-parser-service" "C:\Users\Darsh\AppData\Local\Programs\Python\Python312\python.exe" -m uvicorn main:app --host 0.0.0.0 --port 8001

echo [3/3] Starting Frontend (http://localhost:4200)...
start "Frontend" /D "D:\Project\Portfolio Management system\frontend" npx ng serve --open

echo.
echo All services started! Opening browser at http://localhost:4200
echo.
echo Services:
echo   Frontend:   http://localhost:4200
echo   Backend:    http://localhost:5031
echo   Swagger:    http://localhost:5031/swagger
echo   CAS Parser: http://localhost:8001
echo.
pause
