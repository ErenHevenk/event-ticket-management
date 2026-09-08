using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTicket.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cities",
                columns: table => new
                {
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    plate_code = table.Column<int>(type: "integer", nullable: false),
                    slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cities", x => x.name);
                    table.CheckConstraint("ck_cities_plate_code", "plate_code BETWEEN 1 AND 81");
                });

            migrationBuilder.CreateIndex(
                name: "ix_cities_plate_code",
                table: "cities",
                column: "plate_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cities_slug",
                table: "cities",
                column: "slug",
                unique: true);


            // Three steps between the table and the key, not a delete-and-insert: venues
            // already carry city text, and the foreign key cannot be added until every one of
            // them names a province. The same shape as the category vocabulary swap, and for
            // the same reason - a migration that assumes it can ignore existing rows fails on
            // exactly the databases that matter.

            // 1. The Ministry's list, from data/turkiye-provinces.json (ADR-0210). No uuidv7()
            //    here: the name is the key, so there is no surrogate to generate.
            migrationBuilder.Sql(
                """
                INSERT INTO cities (plate_code, name, slug)
                VALUES
                    (1, 'Adana', 'adana'),
                    (2, 'Adıyaman', 'adiyaman'),
                    (3, 'Afyonkarahisar', 'afyonkarahisar'),
                    (4, 'Ağrı', 'agri'),
                    (5, 'Aksaray', 'aksaray'),
                    (6, 'Amasya', 'amasya'),
                    (7, 'Ankara', 'ankara'),
                    (8, 'Antalya', 'antalya'),
                    (9, 'Ardahan', 'ardahan'),
                    (10, 'Artvin', 'artvin'),
                    (11, 'Aydın', 'aydin'),
                    (12, 'Balıkesir', 'balikesir'),
                    (13, 'Bartın', 'bartin'),
                    (14, 'Batman', 'batman'),
                    (15, 'Bayburt', 'bayburt'),
                    (16, 'Bilecik', 'bilecik'),
                    (17, 'Bingöl', 'bingol'),
                    (18, 'Bitlis', 'bitlis'),
                    (19, 'Bolu', 'bolu'),
                    (20, 'Burdur', 'burdur'),
                    (21, 'Bursa', 'bursa'),
                    (22, 'Çanakkale', 'canakkale'),
                    (23, 'Çankırı', 'cankiri'),
                    (24, 'Çorum', 'corum'),
                    (25, 'Denizli', 'denizli'),
                    (26, 'Diyarbakır', 'diyarbakir'),
                    (27, 'Düzce', 'duzce'),
                    (28, 'Edirne', 'edirne'),
                    (29, 'Elazığ', 'elazig'),
                    (30, 'Erzincan', 'erzincan'),
                    (31, 'Erzurum', 'erzurum'),
                    (32, 'Eskişehir', 'eskisehir'),
                    (33, 'Gaziantep', 'gaziantep'),
                    (34, 'Giresun', 'giresun'),
                    (35, 'Gümüşhane', 'gumushane'),
                    (36, 'Hakkari', 'hakkari'),
                    (37, 'Hatay', 'hatay'),
                    (38, 'Iğdır', 'igdir'),
                    (39, 'Isparta', 'isparta'),
                    (40, 'İstanbul', 'istanbul'),
                    (41, 'İzmir', 'izmir'),
                    (42, 'Kahramanmaraş', 'kahramanmaras'),
                    (43, 'Karabük', 'karabuk'),
                    (44, 'Karaman', 'karaman'),
                    (45, 'Kars', 'kars'),
                    (46, 'Kastamonu', 'kastamonu'),
                    (47, 'Kayseri', 'kayseri'),
                    (48, 'Kırıkkale', 'kirikkale'),
                    (49, 'Kırklareli', 'kirklareli'),
                    (50, 'Kırşehir', 'kirsehir'),
                    (51, 'Kilis', 'kilis'),
                    (52, 'Kocaeli', 'kocaeli'),
                    (53, 'Konya', 'konya'),
                    (54, 'Kütahya', 'kutahya'),
                    (55, 'Malatya', 'malatya'),
                    (56, 'Manisa', 'manisa'),
                    (57, 'Mardin', 'mardin'),
                    (58, 'Mersin', 'mersin'),
                    (59, 'Muğla', 'mugla'),
                    (60, 'Muş', 'mus'),
                    (61, 'Nevşehir', 'nevsehir'),
                    (62, 'Niğde', 'nigde'),
                    (63, 'Ordu', 'ordu'),
                    (64, 'Osmaniye', 'osmaniye'),
                    (65, 'Rize', 'rize'),
                    (66, 'Sakarya', 'sakarya'),
                    (67, 'Samsun', 'samsun'),
                    (68, 'Siirt', 'siirt'),
                    (69, 'Sinop', 'sinop'),
                    (70, 'Sivas', 'sivas'),
                    (71, 'Şanlıurfa', 'sanliurfa'),
                    (72, 'Şırnak', 'sirnak'),
                    (73, 'Tekirdağ', 'tekirdag'),
                    (74, 'Tokat', 'tokat'),
                    (75, 'Trabzon', 'trabzon'),
                    (76, 'Tunceli', 'tunceli'),
                    (77, 'Uşak', 'usak'),
                    (78, 'Van', 'van'),
                    (79, 'Yalova', 'yalova'),
                    (80, 'Yozgat', 'yozgat'),
                    (81, 'Zonguldak', 'zonguldak')
                ON CONFLICT (name) DO NOTHING;
                """);

            // 2. Existing venues take the canonical spelling. Matched on the folded form, so
            //    'Istanbul', 'istanbul' and 'İSTANBUL' all land on 'İstanbul'.
            //
            //    translate() rather than lower() for the Turkish letters: lower() answers to
            //    the database's collation, and under a Turkish one 'ISPARTA' lowers to
            //    'ısparta' - dotless - which then matches nothing. Both I and İ fold to i here,
            //    the same table TurkiyeProvinces.ToSlug uses (ADR-0200, ADR-0210).
            migrationBuilder.Sql(
                """
                UPDATE venues AS v
                SET city = c.name
                FROM cities AS c
                WHERE c.slug = lower(regexp_replace(translate(trim(city), 'İIıŞşĞğÜüÖöÇç', 'iiissgguuoocc'), '[^a-zA-Z]', '', 'g'))
                  AND v.city <> c.name;
                """);

            // 3. Refuse to continue rather than guess. A value that names no province is
            //    somebody's typo or somebody's out-of-scope venue, and picking the nearest
            //    province for them would write a city nobody chose into a column that is about
            //    to become authoritative. This aborts the transaction with the values named.
            migrationBuilder.Sql(
                """
                DO $guard$
                DECLARE offenders text;
                BEGIN
                    SELECT string_agg(DISTINCT quote_literal(city), ', ')
                    INTO offenders
                    FROM venues
                    WHERE city NOT IN (SELECT name FROM cities);

                    IF offenders IS NOT NULL THEN
                        RAISE EXCEPTION
                            'Cannot constrain venues.city: % names no province. Fix these rows, then migrate again - see ADR-0210.',
                            offenders;
                    END IF;
                END $guard$;
                """);

            migrationBuilder.AddForeignKey(
                name: "fk_venues_cities_city",
                table: "venues",
                column: "city",
                principalTable: "cities",
                principalColumn: "name",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_venues_cities_city",
                table: "venues");

            migrationBuilder.DropTable(
                name: "cities");
        }
    }
}
