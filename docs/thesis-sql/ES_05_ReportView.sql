/* =====================================================================
   Експертна система — 5. ПРЕДСТАВЛЕННЯ ДЛЯ POWER BI

   es.v_Report — висновки ЕС у зручному для звітності вигляді:
   українські назви, координати, колір пріоритету, рік прогнозу.
   Підключення в Power BI: SQL Server, режим Import.
   ===================================================================== */

USE EEA_Industrial_DW_1f;
GO

CREATE OR ALTER VIEW es.v_Report AS
SELECT
    a.Case_ID,
    a.[Year]                                    AS [Рік],
    a.[Year] + 1                                AS [Рік прогнозу],
    a.CountryCode                               AS [Код країни],
    CASE a.CountryCode
        WHEN 'AT' THEN N'Австрія'   WHEN 'BE' THEN N'Бельгія'   WHEN 'BG' THEN N'Болгарія'
        WHEN 'CH' THEN N'Швейцарія' WHEN 'CY' THEN N'Кіпр'      WHEN 'CZ' THEN N'Чехія'
        WHEN 'DE' THEN N'Німеччина' WHEN 'DK' THEN N'Данія'     WHEN 'EE' THEN N'Естонія'
        WHEN 'ES' THEN N'Іспанія'   WHEN 'FI' THEN N'Фінляндія' WHEN 'FR' THEN N'Франція'
        WHEN 'GR' THEN N'Греція'    WHEN 'EL' THEN N'Греція'    WHEN 'HR' THEN N'Хорватія'
        WHEN 'HU' THEN N'Угорщина'  WHEN 'IE' THEN N'Ірландія'  WHEN 'IS' THEN N'Ісландія'
        WHEN 'IT' THEN N'Італія'    WHEN 'LI' THEN N'Ліхтенштейн' WHEN 'LT' THEN N'Литва'
        WHEN 'LU' THEN N'Люксембург' WHEN 'LV' THEN N'Латвія'   WHEN 'MT' THEN N'Мальта'
        WHEN 'NL' THEN N'Нідерланди' WHEN 'NO' THEN N'Норвегія' WHEN 'PL' THEN N'Польща'
        WHEN 'PT' THEN N'Португалія' WHEN 'RO' THEN N'Румунія'  WHEN 'RS' THEN N'Сербія'
        WHEN 'SE' THEN N'Швеція'    WHEN 'SI' THEN N'Словенія'  WHEN 'SK' THEN N'Словаччина'
        WHEN 'UK' THEN N'Велика Британія' WHEN 'GB' THEN N'Велика Британія'
        WHEN 'XI' THEN N'Північна Ірландія'
        ELSE ISNULL(a.CountryCode, N'Невідомо')
    END                                         AS [Країна],
    a.FacilityName                              AS [Підприємство],
    CASE a.SectorCode
        WHEN '1' THEN N'Енергетика'              WHEN '2' THEN N'Металургія'
        WHEN '3' THEN N'Мінеральна промисловість' WHEN '4' THEN N'Хімічна промисловість'
        WHEN '5' THEN N'Відходи та стічні води'  WHEN '6' THEN N'Папір і деревина'
        WHEN '7' THEN N'Тваринництво та аквакультура' WHEN '8' THEN N'Харчова промисловість'
        WHEN '9' THEN N'Інші види діяльності'
        ELSE N'Невідомо'
    END                                         AS [Сектор],
    a.ActivityCode                              AS [Вид діяльності],
    CASE a.PollutantCode
        WHEN 'CO2'            THEN N'Діоксид вуглецю (CO₂)'
        WHEN 'CO2EXCLBIOMASS' THEN N'Діоксид вуглецю без біомаси'
        WHEN 'CH4'            THEN N'Метан (CH₄)'
        WHEN 'N2O'            THEN N'Закис азоту (N₂O)'
        WHEN 'CO'             THEN N'Оксид вуглецю (CO)'
        WHEN 'NOX'            THEN N'Оксиди азоту (NOx)'
        WHEN 'SOX'            THEN N'Оксиди сірки (SOx)'
        WHEN 'NH3'            THEN N'Аміак (NH₃)'
        WHEN 'NMVOC'          THEN N'Неметанові леткі органічні сполуки'
        WHEN 'PM10'           THEN N'Тверді частинки PM10'
        WHEN 'PM2.5'          THEN N'Тверді частинки PM2.5'
        WHEN 'TOC'            THEN N'Загальний органічний вуглець (TOC)'
        WHEN 'TOTALNITROGEN'  THEN N'Загальний азот'
        WHEN 'TOTALPHOSPHORUS' THEN N'Загальний фосфор'
        WHEN 'CHLORIDES'      THEN N'Хлориди'
        WHEN 'ZNANDCOMPOUNDS' THEN N'Цинк і сполуки (Zn)'
        WHEN 'NIANDCOMPOUNDS' THEN N'Нікель і сполуки (Ni)'
        WHEN 'CUANDCOMPOUNDS' THEN N'Мідь і сполуки (Cu)'
        WHEN 'PBANDCOMPOUNDS' THEN N'Свинець і сполуки (Pb)'
        WHEN 'CDANDCOMPOUNDS' THEN N'Кадмій і сполуки (Cd)'
        WHEN 'HGANDCOMPOUNDS' THEN N'Ртуть і сполуки (Hg)'
        WHEN 'CRANDCOMPOUNDS' THEN N'Хром і сполуки (Cr)'
        WHEN 'ASANDCOMPOUNDS' THEN N'Миш''як і сполуки (As)'
        ELSE a.PollutantName
    END                                         AS [Забруднювач],
    CAST(a.Release_t AS DECIMAL(18,2))          AS [Викиди, т],
    CAST(a.TrendIndex AS DECIMAL(12,3))         AS [Індекс динаміки],
    CAST(a.ContributionShare AS DECIMAL(6,1))   AS [Внесок у галузь, %],
    CAST(a.AccidentalShare AS DECIMAL(8,2))     AS [Частка аварійних, %],
    ISNULL(a.TrendLevel,    N'Не визначено')    AS [Динаміка],
    ISNULL(a.ContribLevel,  N'Не визначено')    AS [Значущість],
    ISNULL(a.AccidentLevel, N'Не визначено')    AS [Аварійність],
    a.FinalPriorityRank                         AS [Ранг пріоритету],
    a.Priority                                  AS [Пріоритет],
    a.PriorityColor                             AS [Колір пріоритету],
    CASE WHEN a.DataCheckRequired = 1 THEN N'Так' ELSE N'Ні' END AS [Потребує перевірки даних],
    CASE a.ForecastClass
        WHEN N'INCREASE'  THEN N'Зростання'
        WHEN N'DECREASE'  THEN N'Зниження'
        WHEN N'STABLE'    THEN N'Стабільно'
        WHEN N'UNCERTAIN' THEN N'Невизначено'
        ELSE N'Немає прогнозу'
    END                                         AS [Прогноз на наступний рік],
    CASE
        WHEN a.ForecastClass IS NULL          THEN N'—'
        WHEN a.ForecastClass = N'UNCERTAIN'   THEN N'Низька'
        WHEN a.ForecastProbability >= 0.70    THEN N'Висока'
        ELSE N'Середня'
    END                                         AS [Упевненість прогнозу],
    CAST(a.ForecastProbability AS DECIMAL(4,2)) AS [Імовірність прогнозу],
    ISNULL(a.ClusterCode, N'—')                 AS [Кластер],
    ISNULL(a.ClusterName, N'Не класифіковано')  AS [Тип підприємства],
    a.RulesFired                                AS [Правила],
    a.Recommendation                            AS [Рекомендація],
    a.Explanation                               AS [Пояснення],
    s.Coordinates_Lat                           AS [Широта],
    s.Coordinates_Lon                           AS [Довгота]
FROM es.v_Assessment a
JOIN dbo.Dim_Facility f ON f.Facility_INSPIRE_ID = a.Facility_INSPIRE_ID
JOIN dbo.Dim_Site     s ON s.Site_SK = f.Site_SK;
GO

-- Перевірка
SELECT TOP (10) * FROM es.v_Report WHERE [Рік] = 2022 ORDER BY [Ранг пріоритету] DESC, [Викиди, т] DESC;
