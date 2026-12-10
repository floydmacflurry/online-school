# 🎓 OnlineSchool

<p align="center">
  <strong>Настольная онлайн-школа для учеников, преподавателей и администраторов</strong><br>
  Курсы, уроки и прогресс обучения в одном приложении.
</p>

<p align="center">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white">
  <img alt="Avalonia UI" src="https://img.shields.io/badge/UI-Avalonia-8E44AD">
  <img alt="SQLite" src="https://img.shields.io/badge/Database-SQLite-003B57?logo=sqlite&logoColor=white">
  <img alt="Version" src="https://img.shields.io/badge/version-1.0.0-2563EB">
</p>

Кроссплатформенное приложение на **C#**, **Avalonia UI**, **Entity Framework Core** и **SQLite**. Работает на Windows, macOS и Linux.

## ✨ Возможности

| 👨‍🎓 Ученик | 👩‍🏫 Преподаватель | 🛠️ Администратор |
| --- | --- | --- |
| Каталог и поиск курсов | Создание своих курсов | Управление пользователями |
| Запись и изучение уроков | Редактирование курсов и уроков | Управление курсами |
| Отметка уроков и прогресс | Список учеников и их прогресс | Статистика школы |
| Личный профиль | Статистика преподавания | Просмотр учеников и преподавателей |

- Современный интерфейс с навигацией внутри одного окна.
- Ролевые права и хеширование паролей.
- Локальная SQLite база и демонстрационные данные при первом запуске.
- Проверка основных сценариев интеграционными тестами.

## 🚀 Быстрый запуск

Нужен **.NET SDK 10.0.405** или новее в стабильной ветке 10.0.

```bash
git clone https://github.com/floydmacflurry/online-school.git
cd online-school
dotnet restore OnlineSchool.sln
dotnet run --project OnlineSchool/OnlineSchool.csproj
```

Сборка решения:

```bash
dotnet build OnlineSchool.sln
```

Запуск проверок:

```bash
dotnet run --project OnlineSchool.Tests/OnlineSchool.Tests.csproj
```

## 🔑 Демо-аккаунты

Пароль для всех аккаунтов: **`Demo123!`**

| Роль | Почта |
| --- | --- |
| Администратор | `admin@onlineschool.ru` |
| Преподаватель | `teacher@onlineschool.ru` |
| Преподаватель | `teacher2@onlineschool.ru` |
| Ученик | `student@onlineschool.ru` |
| Ученик | `student2@onlineschool.ru` |
| Ученик | `student3@onlineschool.ru` |

## 🧰 Стек

`C#` · `.NET 10` · `Avalonia UI 12` · `EF Core 10` · `SQLite` · `CommunityToolkit.Mvvm`

## 🗂️ Данные

База данных создаётся автоматически при первом запуске. Файл находится в `LocalApplicationData/OnlineSchool/online-school.db` (macOS: `~/Library/Application Support/OnlineSchool/online-school.db`).
