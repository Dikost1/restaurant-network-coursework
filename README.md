# Курсовая работа по «Базам данных»: «Сеть ресторанов»

Вариант 23. Студент АП-426 Ермаков Н. В.

- `КР_БД_Ермаков_АП426.docx` — пояснительная записка.
- `create_restaurant_network.sql` — скрипт создания БД SQLite.
- `lr78/` — приложение на C# (.NET 10, Avalonia UI) с базой `lr78/db/restaurant_is.sqlite`.
- `kr/` — скрипты сборки записки.

## Запуск на Windows

1. Установить **.NET 10 SDK** (https://dotnet.microsoft.com/download/dotnet/10.0), проверить командой `dotnet --version`.
2. Скачать проект: `git clone <адрес репозитория>` или кнопка **Code → Download ZIP** и распаковать.
3. Открыть **PowerShell** или **cmd** в папке `lr78`:
   ```
   cd lr78
   dotnet run --project src\RestaurantIS.App
   ```
   Первый запуск дольше обычного: загружаются пакеты NuGet.
4. Войти одним из тестовых пользователей:

   | Логин | Пароль |
   |---|---|
   | admin | Admin2026 |
   | kitchen | Kitchen2026 |
   | buyer | Buyer2026 |
   | accountant | Account2026 |

Подробнее о модулях и правах — в `lr78/README.md`.
