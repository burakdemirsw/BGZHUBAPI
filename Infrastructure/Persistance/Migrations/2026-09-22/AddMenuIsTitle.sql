-- Menus.IsTitle: menü satırının tıklanabilir bir sayfa değil, alt menüleri gruplayan başlık olduğunu belirtir.

IF COL_LENGTH(N'dbo.Menus', N'IsTitle') IS NULL
BEGIN
    ALTER TABLE [dbo].[Menus]
        ADD [IsTitle] [bit] NOT NULL CONSTRAINT [DF_Menus_IsTitle] DEFAULT (0);
END
GO
