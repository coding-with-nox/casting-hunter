using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CastingRadar.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCrmFase1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CrmOrganizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Categories = table.Column<string>(type: "text", nullable: false),
                    Address = table.Column<string>(type: "text", nullable: true),
                    PostalCode = table.Column<string>(type: "text", nullable: true),
                    City = table.Column<string>(type: "text", nullable: true),
                    Province = table.Column<string>(type: "text", nullable: true),
                    Region = table.Column<string>(type: "text", nullable: true),
                    Country = table.Column<string>(type: "text", nullable: true),
                    Website = table.Column<string>(type: "text", nullable: true),
                    Email = table.Column<string>(type: "text", nullable: true),
                    Phone = table.Column<string>(type: "text", nullable: true),
                    Capacity = table.Column<int>(type: "integer", nullable: true),
                    SpacesAndTech = table.Column<string>(type: "text", nullable: true),
                    Programming = table.Column<string>(type: "text", nullable: true),
                    CodiceFiscale = table.Column<string>(type: "text", nullable: true),
                    SourceUrl = table.Column<string>(type: "text", nullable: true),
                    SourceText = table.Column<string>(type: "text", nullable: true),
                    VerifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Reliability = table.Column<string>(type: "text", nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    TeatroContactName = table.Column<string>(type: "text", nullable: true),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrmOrganizations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Productions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    AlternativeTitle = table.Column<string>(type: "text", nullable: true),
                    Company = table.Column<string>(type: "text", nullable: true),
                    Author = table.Column<string>(type: "text", nullable: true),
                    Director = table.Column<string>(type: "text", nullable: true),
                    Cast = table.Column<string>(type: "text", nullable: true),
                    ShortDescription = table.Column<string>(type: "text", nullable: true),
                    Synopsis = table.Column<string>(type: "text", nullable: true),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: true),
                    Genre = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    InternalNotes = table.Column<string>(type: "text", nullable: true),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Productions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CrmContacts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FirstName = table.Column<string>(type: "text", nullable: false),
                    LastName = table.Column<string>(type: "text", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: true),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "text", nullable: true),
                    Phone = table.Column<string>(type: "text", nullable: true),
                    SourceText = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrmContacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrmContacts_CrmOrganizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "CrmOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Campaigns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    ProductionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Territory = table.Column<string>(type: "text", nullable: true),
                    Strategy = table.Column<string>(type: "text", nullable: true),
                    Manager = table.Column<string>(type: "text", nullable: true),
                    Objectives = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Campaigns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Campaigns_Productions_ProductionId",
                        column: x => x.ProductionId,
                        principalTable: "Productions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Opportunities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Stage = table.Column<string>(type: "text", nullable: false),
                    Priority = table.Column<string>(type: "text", nullable: false),
                    Probability = table.Column<int>(type: "integer", nullable: true),
                    ExpectedValue = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    ExpectedCosts = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    FirstContactDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastContactDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NextAction = table.Column<string>(type: "text", nullable: true),
                    NextActionDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LossReason = table.Column<string>(type: "text", nullable: true),
                    LeadSource = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Opportunities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Opportunities_Campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "Campaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Opportunities_CrmOrganizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "CrmOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrganizationCampaigns",
                columns: table => new
                {
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CampaignId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganizationCampaigns", x => new { x.OrganizationId, x.CampaignId });
                    table.ForeignKey(
                        name: "FK_OrganizationCampaigns_Campaigns_CampaignId",
                        column: x => x.CampaignId,
                        principalTable: "Campaigns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrganizationCampaigns_CrmOrganizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "CrmOrganizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityActivities",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "text", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    ActivityAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DueAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    Outcome = table.Column<string>(type: "text", nullable: true),
                    Notes = table.Column<string>(type: "text", nullable: true),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityActivities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpportunityActivities_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityContacts",
                columns: table => new
                {
                    OpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContactId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityContacts", x => new { x.OpportunityId, x.ContactId });
                    table.ForeignKey(
                        name: "FK_OpportunityContacts_CrmContacts_ContactId",
                        column: x => x.ContactId,
                        principalTable: "CrmContacts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OpportunityContacts_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OpportunityStageChanges",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OpportunityId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OwnerId = table.Column<string>(type: "text", nullable: true),
                    FromStage = table.Column<string>(type: "text", nullable: true),
                    ToStage = table.Column<string>(type: "text", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OpportunityStageChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OpportunityStageChanges_Opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "Opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_OwnerId",
                table: "Campaigns",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_ProductionId",
                table: "Campaigns",
                column: "ProductionId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmContacts_OrganizationId",
                table: "CrmContacts",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmContacts_OwnerId",
                table: "CrmContacts",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmOrganizations_CodiceFiscale",
                table: "CrmOrganizations",
                column: "CodiceFiscale",
                unique: true,
                filter: "\"CodiceFiscale\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CrmOrganizations_Name",
                table: "CrmOrganizations",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_CrmOrganizations_OwnerId",
                table: "CrmOrganizations",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_CrmOrganizations_Region",
                table: "CrmOrganizations",
                column: "Region");

            migrationBuilder.CreateIndex(
                name: "IX_CrmOrganizations_TeatroContactName",
                table: "CrmOrganizations",
                column: "TeatroContactName");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_CampaignId_Stage",
                table: "Opportunities",
                columns: new[] { "CampaignId", "Stage" });

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_OrganizationId",
                table: "Opportunities",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_Opportunities_OwnerId",
                table: "Opportunities",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityActivities_DueAt",
                table: "OpportunityActivities",
                column: "DueAt");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityActivities_OpportunityId",
                table: "OpportunityActivities",
                column: "OpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityActivities_OwnerId",
                table: "OpportunityActivities",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityContacts_ContactId",
                table: "OpportunityContacts",
                column: "ContactId");

            migrationBuilder.CreateIndex(
                name: "IX_OpportunityStageChanges_OpportunityId",
                table: "OpportunityStageChanges",
                column: "OpportunityId");

            migrationBuilder.CreateIndex(
                name: "IX_OrganizationCampaigns_CampaignId",
                table: "OrganizationCampaigns",
                column: "CampaignId");

            migrationBuilder.CreateIndex(
                name: "IX_Productions_OwnerId",
                table: "Productions",
                column: "OwnerId");

            // ── Seed (spec Distribuzione §3.2, §7.7, §8.3): solo crediti confermati e piste da verificare.
            // Nessun email/telefono/capienza/referente/sinossi/durata inventati.
            var now = new DateTime(2026, 12, 9, 0, 0, 0, DateTimeKind.Utc);

            migrationBuilder.InsertData(
                table: "Productions",
                columns: new[] { "Id", "Title", "Company", "Author", "Director", "Cast", "Status", "InternalNotes", "CreatedAt", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0000-00000000a001"), "Penelope", "Voci Fuori Campo", null, null, null, "In preparazione", "Titolo da confermare (nella pianificazione era stato indicato un titolo esteso, non definitivo).", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000a002"), "Le mani", "Voci Fuori Campo", "Llàtzer García", "Angelo Castaldo", "Chiara Cappelli, Federico Serafini", "In distribuzione", "Stato da confermare. Durata, genere, sinossi e scheda tecnica da fornire.", now, now }
                });

            migrationBuilder.InsertData(
                table: "Campaigns",
                columns: new[] { "Id", "Name", "ProductionId", "Territory", "Strategy", "Manager", "Status", "CreatedAt", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0000-00000000c001"), "Penelope — Firenze e Prato", new Guid("00000000-0000-0000-0000-00000000a001"), "Firenze e Prato", "Promozione territoriale e vendita diretta a spazi non convenzionali", null, "Da preparare", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000c002"), "Le mani — Distribuzione nazionale", new Guid("00000000-0000-0000-0000-00000000a002"), "Italia", "Distribuzione teatrale nazionale, contatti diretti e bandi/call", "Chiara Cappelli", "In corso", now, now }
                });

            migrationBuilder.InsertData(
                table: "CrmOrganizations",
                columns: new[] { "Id", "Name", "Categories", "City", "Region", "Reliability", "SourceText", "CreatedAt", "UpdatedAt" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0000-00000000b001"), "Libreria Libri Liberi", "[]", "Firenze", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b002"), "Circolo ARCI Isolotto", "[]", "Firenze", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b003"), "Circolo ARCI Porta al Prato", "[]", "Firenze", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b004"), "Circolo ARCI Mario Bencini", "[]", "Firenze", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b005"), "Officina Giovani", "[]", "Prato", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b006"), "Circolo ARCI I Risorti", "[]", "Prato", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b007"), "Ex Chiesa di San Giovanni", "[]", "Prato", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b008"), "L'appartamento", "[]", "Firenze", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b009"), "Rete/comitato ARCI Firenze", "[]", "Firenze", "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b00a"), "Fondazione Toscana Spettacolo", "[]", null, "Toscana", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b00b"), "ATER Fondazione", "[]", null, "Emilia-Romagna", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b00c"), "Circuito CLAPS", "[]", null, "Lombardia", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b00d"), "Piemonte dal Vivo", "[]", null, "Piemonte", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b00e"), "Teatro Pubblico Pugliese", "[]", null, "Puglia", "DaVerificare", "Pianificazione 2026-12-08", now, now },
                    { new Guid("00000000-0000-0000-0000-00000000b00f"), "AMAT", "[]", null, "Marche", "DaVerificare", "Pianificazione 2026-12-08", now, now }
                });

            migrationBuilder.InsertData(
                table: "OrganizationCampaigns",
                columns: new[] { "OrganizationId", "CampaignId" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0000-00000000b001"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b002"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b003"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b004"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b005"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b006"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b007"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b008"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b009"), new Guid("00000000-0000-0000-0000-00000000c001") },
                    { new Guid("00000000-0000-0000-0000-00000000b00a"), new Guid("00000000-0000-0000-0000-00000000c002") },
                    { new Guid("00000000-0000-0000-0000-00000000b00b"), new Guid("00000000-0000-0000-0000-00000000c002") },
                    { new Guid("00000000-0000-0000-0000-00000000b00c"), new Guid("00000000-0000-0000-0000-00000000c002") },
                    { new Guid("00000000-0000-0000-0000-00000000b00d"), new Guid("00000000-0000-0000-0000-00000000c002") },
                    { new Guid("00000000-0000-0000-0000-00000000b00e"), new Guid("00000000-0000-0000-0000-00000000c002") },
                    { new Guid("00000000-0000-0000-0000-00000000b00f"), new Guid("00000000-0000-0000-0000-00000000c002") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OpportunityActivities");

            migrationBuilder.DropTable(
                name: "OpportunityContacts");

            migrationBuilder.DropTable(
                name: "OpportunityStageChanges");

            migrationBuilder.DropTable(
                name: "OrganizationCampaigns");

            migrationBuilder.DropTable(
                name: "CrmContacts");

            migrationBuilder.DropTable(
                name: "Opportunities");

            migrationBuilder.DropTable(
                name: "Campaigns");

            migrationBuilder.DropTable(
                name: "CrmOrganizations");

            migrationBuilder.DropTable(
                name: "Productions");
        }
    }
}
