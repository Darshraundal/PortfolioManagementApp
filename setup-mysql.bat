@echo off
echo Setting up MySQL service...

"C:\Program Files\MySQL\MySQL Server 8.4\bin\mysqld.exe" --install MySQL84 --datadir="C:\ProgramData\MySQL\Data"
echo Service installed.

net start MySQL84
echo Service started.

"C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" -u root -e "ALTER USER 'root'@'localhost' IDENTIFIED BY 'root';"
echo Password set to: root

echo Done! MySQL is ready.
pause
