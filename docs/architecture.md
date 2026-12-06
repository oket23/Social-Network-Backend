# Архітектура backend

## Коротко

- **Модульний моноліт** на принципах **Clean Architecture**: один застосунок (ASP.NET Core Web API, .NET 10), одна БД,
  але код поділений на шари й модулі з чіткими межами.
- **PostgreSQL** (EF Core + Npgsql, міграції), **ASP.NET Core Identity** + **JWT** (access + refresh).
- **Repository + Service + Unit of Work**.
- **Docker**: локальні залежності через `docker-compose.yml`, API — у Docker-образі.
- **Хостинг (staging):** Render (Docker-контейнер API) + Neon (PostgreSQL) + Supabase Storage (файли, S3 API) +
  Brevo (HTTP API для листів) + UptimeRobot (моніторинг). Production — за тим самим шаблоном пізніше. Деталі — [deployment.md](deployment.md).

## Шари

```mermaid
flowchart LR
    Api["<b>Api</b><br/>контролери, middleware,<br/>фільтри, Program.cs"]
    App["<b>Application</b><br/>сервіси (бізнес-логіка),<br/>DTO, валідатори, інтерфейси"]
    Dom["<b>Domain</b><br/>сутності<br/>(User, RefreshToken...)"]
    Inf["<b>Infrastructure</b><br/>EF Core, репозиторії, UoW,<br/>JWT, SMTP, S3-сховище"]

    Api --> App
    Api -. "лише для DI" .-> Inf
    Inf --> App
    App --> Dom
```

| Шар | Що містить | Від чого залежить |
|---|---|---|
| `SocialNetwork.Domain` | Сутності (`User`, `RefreshToken`), `BaseEntity`, `ISoftDeletable` | ні від чого (лише Identity-модель для `User`) |
| `SocialNetwork.Application` | Сервіси, інтерфейси репозиторіїв і зовнішніх сервісів, Request/Response, валідатори, винятки | Domain |
| `SocialNetwork.Infrastructure` | `AppDbContext`, конфігурації таблиць, міграції, репозиторії, `UnitOfWork`, `JwtTokenService`, `SmtpEmailSender` / `BrevoApiEmailSender`, `S3FileStorage` | Application |
| `SocialNetwork.Api` | Контролери, `GlobalExceptionHandlingMiddleware`, `ValidationFilter`, JWT/CORS/rate limiting, OpenAPI | Application (+ Infrastructure для реєстрації DI) |

**Головне правило:** залежності спрямовані **всередину**. Application не знає про EF Core, SMTP чи хмарні сервіси —
лише про інтерфейси (`IUserRepository`, `IEmailSender`, `IFileStorage`). Тому їх легко підмінити в тестах
і замінити реалізацію без змін бізнес-логіки. Приклад з життя проєкту: сховище файлів перейшло з Azure Blob
на S3 (Supabase) — змінився лише один клас в Infrastructure (`S3FileStorage`) і конфігурація.

> Компроміс: `User` наслідує `IdentityUser<Guid>`, а сервіси використовують `UserManager<User>`.
> Це додає Domain/Application залежність від пакета `Microsoft.Extensions.Identity.Stores`,
> зате не треба писати власне хешування паролів, токени скидання тощо.

## Модулі

Модуль — це папка з однаковою назвою в кожному шарі:

```
Domain/Users              Application/Users              Infrastructure/Persistence/Configurations/Users
Domain/Auth               Application/Auth               Infrastructure/Persistence/Configurations/Auth
Domain/Posts              Application/Posts              Infrastructure/Persistence/Configurations/Posts
Domain/Comments           Application/Comments           Infrastructure/Persistence/Configurations/Comments
```

Поточні модулі: **Auth** (реєстрація, вхід, токени, email), **Users** (кабінет, пошук за ніком, публічний профіль, підписки),
**Posts** (пости з 1–10 фото/відео, стрічка, Reels, вподобайки, перевірка власника при редагуванні й видаленні),
**Comments** (коментарі під дописом, перевірка власника при видаленні; залежить від `IPostService` —
перевіряє, що пост існує й видимий, перш ніж показати чи додати коментар).
Заплановані за ТЗ: Stories, Social (saved), Direct (чат, SignalR),
Notifications, Explore, Settings.

**Правило меж:** модуль не використовує репозиторії іншого модуля напряму — лише його сервіс-інтерфейс
(приклад: `UserProfileService` після зміни пароля викликає `IAuthService.RevokeAllSessions`, а не `IRefreshTokenRepository`).

## Чому модульний моноліт, а не мікросервіси

| Критерій | Модульний моноліт | Мікросервіси |
|---|---|---|
| Час до робочого MVP (1 backend-розробник) | ✅ швидко | ❌ у 2–3 рази довше: кожен сервіс — свій проєкт, БД, Dockerfile, деплой |
| Стрічка, Explore, лічильники (дані з багатьох модулів) | ✅ один SQL-запит з JOIN | ❌ кілька HTTP-викликів між сервісами + агрегація |
| Транзакції (напр. «прийняти запит на підписку + сповіщення») | ✅ звичайна транзакція БД | ❌ saga / outbox |
| Інфраструктура | ✅ API + PostgreSQL | ❌ + API gateway, брокер (RabbitMQ), розподілене трасування |
| Вартість хостингу (безкоштовні тарифи) | ✅ 1 сервіс + 1 БД — вкладаємося у free | ❌ ресурс на кожен сервіс — free-лімітів не вистачить |
| Дебаг, тести, навчання | ✅ один процес | ❌ треба піднімати всі сервіси |
| Незалежне масштабування частин | ❌ масштабується цілком | ✅ |
| Ізоляція збоїв | ❌ збій модуля може покласти API | ✅ |

Для навчального MVP командою з двох розробників переваги мікросервісів (незалежне масштабування, різні команди
на різні сервіси) не потрібні, а їхня ціна — дуже висока. ТЗ вимагає, щоб код був «структурований і придатний
до розширення» — це забезпечують шари й межі модулів.

### Як винести модуль у мікросервіс, якщо знадобиться

1. Модуль уже має власні інтерфейси й не ходить у чужі таблиці — його Application/Infrastructure-папки
   переносяться в окремий проєкт майже без змін.
2. Виклики сервіс-інтерфейсу іншого модуля замінюються на HTTP-клієнт або події через брокер (з outbox-патерном).
3. Окрема БД (або окрема схема) для модуля.

Найкращі кандидати: **Notifications** (асинхронний, природно працює на подіях) і **Media** (важке
завантаження/обробка відео, інший профіль навантаження).

## Як проходить запит

```mermaid
sequenceDiagram
    participant F as Фронтенд
    participant M as Middleware (помилки, CORS, rate limit, JWT)
    participant C as UsersController
    participant V as ValidationFilter
    participant S as UserProfileService
    participant R as UserRepository
    participant U as UnitOfWork
    participant DB as PostgreSQL

    F->>M: PUT /users/me + Bearer токен
    M->>C: користувач автентифікований
    C->>V: UpdateUserProfileRequest
    V-->>C: валідний (інакше 400)
    C->>S: UpdateMe(request)
    S->>R: GetById(currentUserId)
    R->>DB: SELECT
    S->>S: змінює поля сутності
    S->>U: SaveChangesAsync()
    U->>DB: UPDATE
    S-->>C: UserProfileResponse
    C-->>F: 200 { success, message, data }
```

Якщо будь-де кидається виняток (`NotFoundException`, `ConflictException`, `ValidationException`...),
`GlobalExceptionHandlingMiddleware` перетворює його на відповідь з потрібним статусом:

```json
{ "success": false, "message": "Помилка валідації.", "errors": { "Username": ["..."] } }
```

## Автентифікація

- **Access-токен** — JWT (HMAC-SHA256), живе 15 хв, містить `sub` (Id), `email`, `unique_name`, `jti`.
  Фронт надсилає його в заголовку `Authorization: Bearer ...`.
- **Refresh-токен** — випадкові 64 байти, живе 7 днів. У БД — лише **SHA-256 хеш**.
- **Ротація:** кожен `/auth/refresh` відкликає старий токен і видає новий (`ReplacedByTokenHash` — ланцюжок).
- **Виявлення крадіжки:** якщо приходить уже відкликаний токен — відкликаються **всі** сесії користувача.
- Зміна/скидання пароля теж відкликають усі сесії.
- **Захист від перебору:** блокування акаунта після 5 невдалих спроб (15 хв) + rate limiting по IP
  (5 запитів/хв на register, login, confirm-email, resend-confirmation, forgot-password, reset-password).
- Однакова відповідь 401 для «немає користувача» і «невірний пароль»; `forgot-password` завжди відповідає 200 —
  щоб не можна було перевірити, чи зареєстрований email.
- Підтвердження email і скидання пароля — **6-значні коди** з листа (фронт мобільний, посилання там незручні).
  Коди генерує Identity (`TokenOptions.DefaultEmailProvider`, TOTP): у БД не зберігаються, діють кілька хвилин,
  прив'язані до security stamp — після зміни пароля старі коди недійсні. Перебір коду обмежує rate limiting;
  `confirm-email` до того ж вимагає вхід, тож перевірити можна лише свій код.

## Схема БД

```mermaid
erDiagram
    users ||--o{ refresh_tokens : "має"
    users ||--o{ posts : "автор"
    posts ||--|{ post_media : "1-10 фото/відео"
    posts ||--o{ post_likes : "вподобайки"
    users ||--o{ post_likes : "ставить"
    users ||--o{ follows : "підписник"
    users ||--o{ follows : "на кого"
    posts ||--o{ comments : "коментарі"
    users ||--o{ comments : "автор"
    users ||--o{ user_roles : ""
    roles ||--o{ user_roles : ""

    users {
        uuid id PK
        varchar user_name "унікальний, 3-30"
        varchar email "унікальний"
        text password_hash
        bool email_confirmed
        varchar display_name "50"
        varchar bio "160, null"
        varchar website_url "200, null"
        varchar avatar_url "500, null"
        bool is_private
        timestamptz created_at
        timestamptz deleted_at "soft delete"
    }
    refresh_tokens {
        uuid id PK
        uuid user_id FK
        varchar token_hash "SHA-256, унікальний"
        timestamptz expires_at
        timestamptz revoked_at
        varchar replaced_by_token_hash
        timestamptz created_at
    }
    posts {
        uuid id PK
        uuid author_id FK
        varchar caption "2200, null"
        timestamptz created_at "індекс для стрічки"
        timestamptz updated_at "null"
        timestamptz deleted_at "soft delete"
    }
    post_media {
        uuid id PK
        uuid post_id FK
        varchar url "500, файл у S3"
        int type "0 = Image, 1 = Video (в API — рядок)"
        int position "порядок у каруселі"
        timestamptz created_at
    }
    follows {
        uuid follower_id PK "FK, ключ (follower_id, followee_id)"
        uuid followee_id PK "FK, індекс (followee_id, status)"
        int status "0 = Pending (запит), 1 = Accepted"
        timestamptz created_at
    }
    post_likes {
        uuid post_id PK "FK, ключ (post_id, user_id)"
        uuid user_id PK "FK"
        timestamptz created_at
    }
    comments {
        uuid id PK
        uuid post_id FK
        uuid author_id FK
        varchar text "2200"
        timestamptz created_at "індекс (post_id, created_at)"
    }
    failed_file_deletions {
        uuid id PK
        varchar url "500, файл у S3, що не вдалося видалити"
        int attempts "скільки разів уже пробували повторно"
        varchar last_error "1000, null"
        timestamptz next_attempt_at "індекс — за ним шукає фонова служба"
        timestamptz created_at
    }
```

**Пости:**
- Фото й відео лежать у S3-сховищі (`posts/{authorId}/{guid}.jpg`), у БД — лише URL і тип (`MediaType`).
  Фото: JPEG/PNG/WEBP до 5 МБ; відео: MP4/MOV/WEBM до 50 МБ; усі файли поста разом — до 150 МБ.
  Якщо пост не вдалося зберегти, уже завантажені файли видаляються.
  В API тип приходить рядком: `media[].type` = `"image"` або `"video"`.
- Видалення поста — soft delete (рядок лишається з `deleted_at`), а файли фото видаляються зі сховища,
  щоб вони не відкривались за прямим посиланням.
- Стрічка (`GET /feed`): пости всіх публічних акаунтів, власні та приватних акаунтів, на які користувач підписаний; новіші зверху.
  Приватний акаунт бачать лише власник і прийняті підписники (дописи, коментарі, вподобайки, списки підписок).
- Reels (`GET /reels`): та сама вибірка, що й у стрічці, але лише дописи, де є хоча б одне відео (`media[].type = "video"`).
  Окремої таблиці немає — Reels це просто відеодописи; видалений допис зникає звідси так само, як зі стрічки.
- Пагінація курсором: `?cursor=<nextCursor>&limit=20` (`limit` до 50). Курсор — опаковий токен
  `(created_at, id)` останнього поста (не лише `created_at` — інакше пости з однаковим часом створення
  губились на межі сторінок), тож нові пости зверху не зсувають сторінки й не дають дублів.

**Підписки** (модуль Users, таблиця `follows`):
- На публічний акаунт підписка одразу `Accepted`, на приватний — `Pending` (запит), доки власник не прийме.
  Акаунт став публічним — усі запити приймаються автоматично. Уже прийнята підписка назад у запит не перетворюється.
- Ключ `(follower_id, followee_id)` і `INSERT ... ON CONFLICT DO NOTHING`, як у вподобайок: повторні й одночасні запити безпечні.
  На себе підписатися не можна — 400 у сервісі і `CHECK` у БД.
- Правило видимості приватного акаунта — одне на всі модулі: `IFollowService.CanSeeContent`. Стрічка застосовує те саме
  правило одним SQL-запитом (`PostRepository` читає `follows` через JOIN — це лише читання, не зміна чужих даних).
- Лічильники видно всім, навіть у приватного акаунта; самі списки — лише власнику й підписникам.

**Вподобайки:**
- `POST` / `DELETE /posts/{id}/like` ідемпотентні: повторний запит дає 200 з тим самим лічильником.
- Одну вподобайку на користувача гарантує сама БД — складений ключ `(post_id, user_id)`. Додавання — один запит
  `INSERT ... ON CONFLICT DO NOTHING`: «перевірити, чи є, а потім додати» при двох одночасних натисканнях дало б помилку.
  Тому `IPostLikeRepository` (єдиний виняток разом з `RevokeAllForUser`) пише в БД одразу, без `IUnitOfWork`.
- Лічильник рахується з `post_likes`, а не зберігається окремою колонкою — не може розійтися з реальністю.
  Для сторінки стрічки це один додатковий запит (`GROUP BY post_id`), а не запит на кожен допис.
- Живуть у модулі Posts: окремий модуль залежав би від Posts (видимість допису), а Posts — від нього (лічильник у стрічці).

**Коментарі:**
- Фізично видаляються (без `deleted_at`) — автор може видалити лише свій коментар (403 інакше).
- Видимість завʼязана на пост: `HasQueryFilter` на `comments` перевіряє `post.deleted_at`/`post.author.deleted_at`
  так само, як `post_media` — видалення допису прибирає і його коментарі з усіх відповідей API без зайвого коду
  в `PostService` (без циклічної залежності Posts ↔ Comments на рівні сервісів).
- Пагінація курсором — так само, як у постів: `?cursor=<nextCursor>&limit=20`, новіші коментарі зверху.

**Стійке видалення файлів:** якщо видалення файлу зі сховища (старий аватар, фото/відео видаленого поста)
падає мережевою помилкою, запит користувача все одно завершується успішно — рядок потрапляє в
`failed_file_deletions` (`IFileCleanupService`), а фонова служба `FileCleanupBackgroundService`
(Infrastructure/Storage) раз на годину повторює спробу з експоненційним бекофом, доки файл не видалиться
або не вичерпає ліміт спроб (лишається в таблиці для ручного розбору). Саме раз на годину, а не частіше:
кожен прохід — запит до БД, а Neon засинає лише після 5 хв без запитів (див. «Хостинг» нижче).

Також таблиці Identity (`user_claims`, `user_logins`, `user_tokens`, `role_claims`) і `data_protection_keys`.
Назви таблиць і колонок — у `snake_case` (стандарт PostgreSQL), налаштовано через `UseSnakeCaseNamingConvention()`.

Заплановані зв'язки:
`stories`, `saved_posts`,
`chats`, `messages`, `notifications`, `chat_themes`.

## Середовища

| | Local | Staging | Production |
|---|---|---|---|
| Гілка | будь-яка | `dev` | `main` (ще не налаштовано) |
| API | Rider / `dotnet run` (або `docker compose --profile full`) | Render, Docker-контейнер (free) | Render (за тим самим `render.yaml`) |
| БД | PostgreSQL у Docker | Neon (окремий проєкт) | Neon (окремий проєкт) |
| Файли | RustFS у Docker (S3) | Supabase Storage (S3), bucket `media` | Supabase Storage (S3) |
| Пошта | SMTP → smtp4dev у Docker | Brevo HTTP API (SMTP на Render free заблокований) | Brevo HTTP API |
| Секрети | `dotnet user-secrets` | змінні Render + GitHub Environment `staging` | змінні Render + GitHub Environment `production` |
| Документація API | `/scalar` | `/scalar` (`OpenApi__Enabled=true`) | вимкнено |

**CI/CD (GitHub Actions):** `ci.yml` — збірка і тести на кожен PR; `deploy-staging.yml` — на push у `dev`:
тести → міграції БД (Neon) → Render Deploy Hook (Render збирає `Dockerfile`) → перевірка `/health`.
Інфраструктура сервісу описана кодом у `render.yaml` (Render Blueprint). Покроково — [deployment.md](deployment.md).

## Резервне копіювання та відновлення

- **Щоденний дамп:** `.github/workflows/backup.yml` о 03:00 UTC робить `pg_dump` staging-БД і зберігає його
  як GitHub artifact 14 днів (scheduled-запуски працюють з гілки `main`).
- **Neon** додатково дозволяє відновити БД на момент у недалекому минулому (глибина історії залежить від тарифу).
- **Відновлення з дампу:**
  ```bash
  docker run --rm -v "$PWD:/backup" postgres:17 \
    pg_restore --clean --if-exists --no-owner -d "<STAGING_DB_URL>" /backup/staging-<дата>.dump
  ```
  Деталі — [deployment.md](deployment.md#бекап-і-відновлення).

## Моніторинг і логи

- `GET /health` — API живий **і** БД доступна (перевірка після деплою).
- `GET /health/live` — лише «процес працює», без БД. Його перевіряє Render (health check) і пінгує **UptimeRobot**
  кожні 5 хв: free-сервіс Render не засинає, а БД Neon може засинати й не витрачає безкоштовний ліміт обчислень.
  UptimeRobot також надсилає лист, якщо API недоступний. Публічна сторінка доступності: https://stats.uptimerobot.com/QX76uZtgtw
- Успішні запити до `/health*` не пишуться в логи (рівень Verbose), щоб не засмічувати їх перевірками кожні 5 секунд;
  помилки health-перевірок логуються як Error.
- Логи — Serilog у stdout: локально в консолі, на Render — вкладка **Logs** сервісу.
- Необроблені помилки логуються з `traceId`; клієнт у production бачить лише «Внутрішня помилка сервера» + `traceId`.
