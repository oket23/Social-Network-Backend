# Social Network Backend

Backend навчального клону Instagram: REST API на **ASP.NET Core (.NET 10)**, **PostgreSQL**,
**ASP.NET Core Identity + JWT**, Docker. Staging розгорнуто на Render.

| Середовище | Адреса |
|---|---|
| **API (staging)** | https://socialnetwork-api-staging.onrender.com |
| **Документація API** | https://socialnetwork-api-staging.onrender.com/scalar · специфікація [`/openapi/v1.json`](https://socialnetwork-api-staging.onrender.com/openapi/v1.json) |
| **Статус і доступність** | https://stats.uptimerobot.com/QX76uZtgtw |


- Деплой і налаштування сервісів: [docs/deployment.md](docs/deployment.md)
- Архітектура (модульний моноліт, Clean Architecture): [docs/architecture.md](docs/architecture.md)
- Пояснення кожного рішення і як повторити з нуля: [docs/learning-guide.md](docs/learning-guide.md)
- Правила для Claude Code / розробників: [CLAUDE.md](CLAUDE.md)

## Стек

| | |
|---|---|
| API | ASP.NET Core Web API, контролери, OpenAPI + Scalar |
| БД | PostgreSQL 17, EF Core 10 (Npgsql), міграції |
| Авторизація | ASP.NET Core Identity, JWT access (15 хв) + refresh (7 днів, ротація) |
| Валідація | FluentValidation |
| Файли | S3-сумісне сховище: Supabase Storage (локально RustFS) |
| Пошта | Brevo HTTP API на staging; локально SMTP (MailKit) → smtp4dev |
| Логи | Serilog |
| Тести | xUnit, WebApplicationFactory, Testcontainers |
| Інфраструктура | Docker, GitHub Actions, Render (API), Neon (PostgreSQL), UptimeRobot (моніторинг) |

## Структура

```
src/
  SocialNetwork.Domain          сутності
  SocialNetwork.Application     бізнес-логіка (сервіси), DTO, валідатори
  SocialNetwork.Infrastructure  EF Core, репозиторії, Unit of Work, JWT, SMTP, S3-сховище, міграції
  SocialNetwork.Api             контролери, middleware, Program.cs, Dockerfile
tests/
  SocialNetwork.Tests           unit + інтеграційні тести
docs/                           архітектура, деплой, гайд, дизайн профілю
docker-compose.yml              PostgreSQL, smtp4dev, RustFS (+ API з профілем full)
render.yaml                     опис сервісу на Render
.github/workflows/              CI (тести), деплой staging, щоденний бекап БД
```

## Швидкий старт

Потрібні: [Docker Desktop](https://www.docker.com/products/docker-desktop/), .NET SDK 10, Rider або VS.

```bash
# 1. Залежності: PostgreSQL, smtp4dev (пошта), RustFS (файли)
docker compose up -d

# 2. Секрет для підпису JWT (один раз; зберігається поза репозиторієм)
dotnet user-secrets set "Jwt:Key" "будь-який-випадковий-рядок-мінімум-32-символи" --project src/SocialNetwork.Api

# 3. Запуск (або ▶ у Rider). Міграції БД застосовуються автоматично при старті в Development.
dotnet run --project src/SocialNetwork.Api
```

Крок 2 — **один раз на комп'ютер**. Щодня достатньо `docker compose up -d` і запуску API.

Усе в Docker, без .NET (зручно для фронтенду): `cp .env.example .env`, потім
`docker compose --profile full up -d --build` → http://localhost:8080/scalar.

| URL | Що це |
|---|---|
| http://localhost:5298/scalar | документація API (кнопка Auth → вставити `accessToken`) |
| http://localhost:5298/health | перевірка стану (API + БД) |
| http://localhost:5080 | smtp4dev — усі листи (підтвердження email, скидання пароля) |
| http://localhost:9001 | консоль RustFS — завантажені файли (логін/пароль з `.env.example`: `devaccess` / `devsecret123`) |

Тести: `dotnet test` (Docker має бути запущений — інтеграційні тести піднімають власний PostgreSQL).

## API

Усі відповіді в єдиному форматі:

```jsonc
// успіх
{ "success": true, "message": "OK", "data": { ... } }
// помилка
{ "success": false, "message": "Помилка валідації.", "errors": { "Username": ["..."] } }
```

| Метод | Маршрут | Авторизація | Опис |
|---|---|---|---|
| POST | `/auth/register` | — | реєстрація **email або телефоном** (рівно одне з двох) + username, displayName, password → токени |
| POST | `/auth/login` | — | вхід за email, username або номером телефону → токени |
| POST | `/auth/refresh` | — | нова пара токенів за refresh-токеном |
| POST | `/auth/logout` | — | відкликати refresh-токен |
| POST | `/auth/confirm-email` | Bearer | підтвердження email 6-значним кодом з листа (`{ code }`) |
| POST | `/auth/resend-confirmation` | Bearer | надіслати лист з кодом підтвердження ще раз |
| POST | `/auth/confirm-phone` | Bearer | підтвердження номера телефону 6-значним кодом з SMS (`{ code }`) |
| POST | `/auth/resend-phone-confirmation` | Bearer | надіслати SMS з кодом підтвердження ще раз |
| POST | `/auth/forgot-password` | — | лист з кодом для скидання пароля (`{ email }`) |
| POST | `/auth/reset-password` | — | новий пароль за кодом з листа (`{ email, code, newPassword }`) |
| GET | `/users/me` | Bearer | мій профіль |
| PUT | `/users/me` | Bearer | редагування профілю |
| PUT | `/users/me/password` | Bearer | зміна пароля |
| POST | `/users/me/avatar` | Bearer | аватар (multipart, поле `file`, JPEG/PNG/WEBP ≤ 5 МБ) |
| GET | `/users/search?query&limit` | Bearer | пошук за початком ніка → `[{ id, username, displayName, avatarUrl }]` (`limit` до 50) |
| GET | `/users/{username}` | Bearer | публічний профіль (без email і телефону): `isPrivate`, `isMe`, `postsCount`, `followersCount`, `followingCount`, `followStatus` |
| POST | `/users/{username}/follow` | Bearer | підписатися → `{ status, followersCount }`; `status`: `"following"` (публічний) або `"requested"` (приватний) |
| DELETE | `/users/{username}/follow` | Bearer | відписатися або скасувати запит → `{ status: "none", followersCount }` |
| GET | `/users/{username}/followers?cursor&limit` | Bearer | підписники → `{ items: [{ id, username, displayName, avatarUrl }], nextCursor }`; приватний акаунт — лише власнику й підписникам |
| GET | `/users/{username}/following?cursor&limit` | Bearer | підписки, той самий формат |
| GET | `/users/me/follow-requests?cursor&limit` | Bearer | вхідні запити на підписку (приватний акаунт) |
| POST | `/users/me/follow-requests/{username}/accept` | Bearer | прийняти запит |
| DELETE | `/users/me/follow-requests/{username}` | Bearer | відхилити запит |
| POST | `/posts` | Bearer | новий пост (multipart: `caption` + 1–10 полів `files`; фото JPEG/PNG/WEBP ≤ 5 МБ, відео MP4/MOV/WEBM ≤ 50 МБ, разом ≤ 150 МБ); у відповіді `media[].type` = `"image"` / `"video"` |
| GET | `/posts/{id}` | Bearer | один пост (у кожному пості також `likesCount`, `isLiked` та `isSaved`) |
| PUT | `/posts/{id}` | Bearer | змінити підпис `{ caption }` — лише автор (інакше `403`) |
| DELETE | `/posts/{id}` | Bearer | видалити пост — лише автор (інакше `403`) |
| POST | `/posts/{id}/like` | Bearer | поставити вподобайку → `{ postId, likesCount, isLiked }`; повторно — без змін |
| DELETE | `/posts/{id}/like` | Bearer | зняти вподобайку → `{ postId, likesCount, isLiked }`; повторно — без змін |
| POST | `/posts/{id}/save` | Bearer | зберегти допис (приватно, лише для себе) → `{ postId, isSaved }`; повторно — без змін |
| DELETE | `/posts/{id}/save` | Bearer | зняти зі збережених → `{ postId, isSaved }`; повторно — без змін |
| GET | `/feed?cursor&limit` | Bearer | стрічка, новіші зверху; `data: { items, nextCursor }` |
| GET | `/reels?cursor&limit` | Bearer | Reels: дописи, де є хоча б одне відео; формат і правила видимості — як у `/feed` |
| GET | `/users/{username}/posts?cursor&limit` | Bearer | пости користувача (сітка профілю); приватний акаунт — лише власнику й підписникам, іншим `403` |
| GET | `/users/me/saved?cursor&limit` | Bearer | власні збережені дописи, новіші (за часом збереження) зверху |
| GET | `/health` | — | стан API і БД |
| GET | `/health/live` | — | лише «API живий», без БД (для пінгу UptimeRobot) |
| GET | `/` | — | перенаправляє на `/scalar` (де документація увімкнена) |

Rate limiting: 5 запитів/хв з однієї IP на `register`, `login`, `confirm-email`, `resend-confirmation`,
`confirm-phone`, `resend-phone-confirmation`, `forgot-password`, `reset-password` (відповідь `429`).

**Для фронтенду:**
- Авторизація: після `login`/`register` надсилати `Authorization: Bearer <accessToken>`; на `401` — `POST /auth/refresh`
  з `refreshToken` і повторити запит; refresh теж `401` → на сторінку входу.
- Access-токен живе 15 хв, refresh — 7 днів і **одноразовий** (після refresh використовувати новий).
- Листи й SMS містять **6-значний код**, а не посилання (фронт — мобільний застосунок на Expo): користувач вводить код у застосунку.
  Код дійсний кілька хвилин; прострочився — `resend-confirmation`/`resend-phone-confirmation` або повторний `forgot-password`.
- Реєстрація телефоном: `phoneNumber` у форматі E.164 (`+380501234567`), без `email`. Скидання пароля (`forgot-password`)
  поки працює лише через email.
- Адресу вебверсії фронту треба додати в CORS (`Cors__AllowedOrigins__0`, `__1`, ... на Render), інакше браузер
  блокуватиме запити. Для застосунку на телефоні CORS не потрібен.
- Лічильники профілю (`postsCount`, `followersCount`, `followingCount`) і `followStatus` віддає `GET /users/{username}` —
  і для чужого, і для власного профілю (`isMe: true`). `GET /users/me` — це особистий кабінет (email, телефон), без лічильників.
- Типи для TypeScript можна згенерувати з `/openapi/v1.json` (наприклад, `openapi-typescript`).

### Сесія: вхід, відновлення, вихід

| Крок | Що робить клієнт | Запит |
|---|---|---|
| Вхід / реєстрація | зберігає `refreshToken` у захищеному сховищі (телефон: SecureStore; веб: localStorage), `accessToken` — лише в пам'яті | `POST /auth/login`, `POST /auth/register` |
| Кожен запит | заголовок `Authorization: Bearer <accessToken>` | — |
| Відповідь `401` | один раз оновлює пару токенів і повторює запит; паралельні запити чекають той самий refresh | `POST /auth/refresh { refreshToken }` |
| Запуск застосунку / перезавантаження сторінки | бере збережений `refreshToken` і одразу робить refresh — так відновлюється сесія | `POST /auth/refresh` |
| Refresh повернув `401` | сесія недійсна: видалити збережений токен, показати вхід | — |
| Вихід | відкликає refresh-токен на сервері й видаляє його локально | `POST /auth/logout { refreshToken }` |

Важливо:
- Refresh-токен **одноразовий**: після кожного refresh зберігати новий. Якщо використати старий ще раз, сервер вирішить,
  що токен вкрали, і **завершить усі сесії** користувача.
- Зміна чи скидання пароля теж завершують усі сесії — після цього потрібен новий вхід.
- Мережева помилка або `5xx` під час refresh — не привід виходити з акаунта: токен лишається, запит можна повторити.

### Перед показом на staging

1. За кілька хвилин до показу відкрити https://socialnetwork-api-staging.onrender.com/health і дочекатися відповіді:
   безкоштовний Render засинає, і перший запит може йти до хвилини. Далі сервер не засинає, поки його пінгує UptimeRobot.
2. Адреса вебзбірки має бути в CORS на Render (`Cors__AllowedOrigins__N`), інакше в браузері не працюватиме навіть вхід.
3. Демо-акаунти (`yuno_author`, `yuno_viewer`) мають бути підтверджені заздалегідь; паролі — не в репозиторії й не в чаті.

## Конфігурація

| Ключ | Опис | Де задається |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | рядок підключення PostgreSQL | Dev: `appsettings.Development.json` (локальний Docker); staging: Render (Neon) |
| `Jwt:Key` | секрет підпису JWT (≥ 32 символи) | Dev: user-secrets; staging: Render (генерується) |
| `Jwt:AccessTokenMinutes`, `Jwt:RefreshTokenDays` | терміни дії токенів | `appsettings.json` |
| `Smtp:*` | Host, Port, Security (None/StartTls/...), Username, Password, FromEmail — відправка через SMTP | Dev: smtp4dev |
| `Brevo:ApiKey`, `Brevo:FromEmail` | відправка через HTTP API Brevo; якщо `ApiKey` задано — замість SMTP (Render free блокує SMTP) | staging: Render |
| `Twilio:AccountSid`, `Twilio:AuthToken`, `Twilio:FromNumber` | відправка SMS через HTTP API Twilio; якщо порожні — SMS лише логуються (Dev) | staging: Render |
| `Storage:*` | ServiceUrl, Region, AccessKey, SecretKey, BucketName, PublicBaseUrl — S3-сховище | Dev: RustFS; staging: Render (Supabase) |
| `Cors:AllowedOrigins` | дозволені адреси фронту (без `/` в кінці) | Render: `Cors__AllowedOrigins__0`, `__1`, ... — по змінній на адресу |
| `OpenApi:Enabled` | показувати `/scalar` поза Development | staging: `true` |

У змінних середовища (Render, Docker) двокрапка замінюється на `__`: `Jwt__Key`, `ConnectionStrings__DefaultConnection`.

## Деплой

Push у `dev` → GitHub Actions ([deploy-staging.yml](.github/workflows/deploy-staging.yml)):
тести → міграції БД (Neon) → деплой на Render → перевірка `/health`. Кожен PR перевіряється `ci.yml` (збірка + тести).
Щоденний бекап БД — [backup.yml](.github/workflows/backup.yml).

Налаштування сервісів з нуля, бекап і відновлення, діагностика — [docs/deployment.md](docs/deployment.md).

## Правила роботи з Git

**Гілки**
- `main`: стабільна версія, лише через Pull Request з `dev`
- `dev`: поточна розробка, лише через Pull Request
- `feature/<короткий-опис>`: нова функція, наприклад `feature/auth-register`
- `fix/<опис>`: виправлення помилок

**Процес**
1. Взяти картку в Trello, перенести в In Progress
2. Створити гілку від актуальної `dev`
3. Робити невеликі коміти
4. Відкрити Pull Request у `dev`, посилання на картку Trello в описі
5. Мінімум 1 approve від іншого розробника, картка переходить у Code Review
6. Після merge видалити гілку, картку перенести в Done

**Коміти:** `feat: додано реєстрацію`, `fix: помилка валідації email`, `docs: оновлено README`

**Заборонено:** пушити напряму в `main`/`dev`, комітити паролі й ключі.
