using Microsoft.EntityFrameworkCore;
using UniversityLostAndFound.Models;

namespace UniversityLostAndFound.Data;

public static class DbInitializer
{
    /// <summary>
    /// Ensures existing SQLite databases created before authentication was added
    /// receive the new auth tables and optional Item author columns without losing data.
    /// </summary>
    public static void EnsureSchemaUpToDate(AppDbContext db)
    {
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS "StudentUsers" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_StudentUsers" PRIMARY KEY AUTOINCREMENT,
                "FullName" TEXT NOT NULL,
                "Contact" TEXT NOT NULL,
                "PhoneNumber" TEXT NULL,
                "BuildingKey" TEXT NOT NULL,
                "Institute" TEXT NULL,
                "StudyGroup" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL
            );
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_StudentUsers_Contact" ON "StudentUsers" ("Contact");

            CREATE TABLE IF NOT EXISTS "AuthCodes" (
                "Id" INTEGER NOT NULL CONSTRAINT "PK_AuthCodes" PRIMARY KEY AUTOINCREMENT,
                "Contact" TEXT NOT NULL,
                "Code" TEXT NOT NULL,
                "ExpiresAt" TEXT NOT NULL,
                "IsUsed" INTEGER NOT NULL,
                "CreatedAt" TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS "IX_AuthCodes_Contact_Code" ON "AuthCodes" ("Contact", "Code");
            """);

        var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var existingUserColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var conn = db.Database.GetDbConnection();
        var shouldClose = conn.State != System.Data.ConnectionState.Open;
        if (shouldClose)
        {
            conn.Open();
        }

        try
        {
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "PRAGMA table_info(\"Items\");";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    existingColumns.Add(reader.GetString(1));
                }
            }

            using (var userCmd = conn.CreateCommand())
            {
                userCmd.CommandText = "PRAGMA table_info(\"StudentUsers\");";
                using var userReader = userCmd.ExecuteReader();
                while (userReader.Read())
                {
                    existingUserColumns.Add(userReader.GetString(1));
                }
            }
        }
        finally
        {
            if (shouldClose)
            {
                conn.Close();
            }
        }

        if (!existingUserColumns.Contains("Institute"))
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE \"StudentUsers\" ADD COLUMN \"Institute\" TEXT NULL;");
        }

        if (!existingUserColumns.Contains("PhoneNumber"))
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE \"StudentUsers\" ADD COLUMN \"PhoneNumber\" TEXT NULL;");
        }

        db.Database.ExecuteSqlRaw("""
            UPDATE "StudentUsers"
            SET "PhoneNumber" = '+7 701 555 01 01'
            WHERE "Contact" = 'student@uni.edu.kz' AND ("PhoneNumber" IS NULL OR "PhoneNumber" = '');
            """);

        if (!existingColumns.Contains("UserId"))
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE \"Items\" ADD COLUMN \"UserId\" INTEGER NULL;");
        }

        if (!existingColumns.Contains("AuthorName"))
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE \"Items\" ADD COLUMN \"AuthorName\" TEXT NULL;");
        }

        if (!existingColumns.Contains("AuthorGroup"))
        {
            db.Database.ExecuteSqlRaw("ALTER TABLE \"Items\" ADD COLUMN \"AuthorGroup\" TEXT NULL;");
        }

        // Map legacy demo location keys to the updated university campus locations
        db.Database.ExecuteSqlRaw("""
            UPDATE "Items" SET "LocationKey" = 'Loc_Dorm3' WHERE "LocationKey" = 'Loc_Dorm';
            UPDATE "Items" SET "LocationKey" = 'Loc_MainBuilding' WHERE "LocationKey" = 'Loc_Library';
            UPDATE "Items" SET "LocationKey" = 'Loc_Seikhun' WHERE "LocationKey" = 'Loc_Canteen';
            """);
    }

    public static void Seed(AppDbContext db)
    {
        if (!db.StudentUsers.Any())
        {
            db.StudentUsers.Add(new StudentUser
            {
                FullName = "Нұрдаулет Серіков",
                Contact = "student@uni.edu.kz",
                PhoneNumber = "+7 701 555 01 01",
                BuildingKey = "Loc_Building1",
                Institute = "Институт инженерии и технологий",
                StudyGroup = "IT-23-1",
                CreatedAt = DateTime.UtcNow.AddDays(-7)
            });
            db.SaveChanges();
        }

        if (db.Items.Any())
        {
            return;
        }

        var now = DateTime.UtcNow;

        var items = new List<Item>
        {
            new()
            {
                Type = ItemType.Found,
                Status = ItemStatus.Active,
                Title = "Наушники AirPods Pro (белый кейс)",
                Description = "Найдены на втором этаже возле аудитории 204 после второй пары. Кейс в прозрачном чехле.",
                CategoryKey = "Cat_Tech",
                LocationKey = "Loc_Building1",
                SecretQuestion = "Какая наклейка приклеена на внутренней стороне чехла?",
                ContactInfo = "@aibek_campus / +7 701 555 12 34",
                CreatedAt = now.AddHours(-18)
            },
            new()
            {
                Type = ItemType.Lost,
                Status = ItemStatus.Active,
                Title = "Студенттік билет және оқу карточкасы",
                Description = "Бас ғимараттағы оқу залында ұмытып кеттім. Аты-жөнім: Әлішер Нұрланов, IT факультеті.",
                CategoryKey = "Cat_Docs",
                LocationKey = "Loc_MainBuilding",
                SecretQuestion = "Студенттік билеттің соңғы 3 цифры қандай?",
                ContactInfo = "@alisher_it",
                CreatedAt = now.AddDays(-1).AddHours(-4)
            },
            new()
            {
                Type = ItemType.Found,
                Status = ItemStatus.Active,
                Title = "Black Dell Laptop Charger 65W USB-C",
                Description = "Found plugged into a wall outlet near the entrance of SEIKHUN sports complex around lunchtime.",
                CategoryKey = "Cat_Tech",
                LocationKey = "Loc_Seikhun",
                SecretQuestion = "What color is the velcro cable tie wrapped around the cord?",
                ContactInfo = "+7 777 890 45 12 (WhatsApp / Telegram)",
                CreatedAt = now.AddDays(-2)
            },
            new()
            {
                Type = ItemType.Lost,
                Status = ItemStatus.Active,
                Title = "Связка ключей от общежития с синим брелоком",
                Description = "Потерял ключи по дороге из 2-го корпуса в общежитие №3. На связке 3 ключа и магнитный пропуск.",
                CategoryKey = "Cat_Keys",
                LocationKey = "Loc_Dorm3",
                SecretQuestion = "Какой номер комнаты написан на бирке?",
                ContactInfo = "@daniyar_k",
                CreatedAt = now.AddHours(-6)
            },
            new()
            {
                Type = ItemType.Found,
                Status = ItemStatus.HandedOver,
                Title = "Қара қолшатыр (Black Umbrella)",
                Description = "Студенттер сарайының кіреберісінде табылды. Иесімен байланысып, тапсырылды.",
                CategoryKey = "Cat_Other",
                LocationKey = "Loc_StudentPalace",
                SecretQuestion = "Қолшатырдың сабында қандай бренд жазылған?",
                ContactInfo = "@madina_uni",
                CreatedAt = now.AddDays(-3),
                HandedOverAt = now.AddHours(-5)
            }
        };

        db.Items.AddRange(items);
        db.SaveChanges();
    }
}
