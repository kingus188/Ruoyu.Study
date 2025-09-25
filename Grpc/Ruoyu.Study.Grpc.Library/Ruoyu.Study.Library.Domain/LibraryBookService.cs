using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Input;
using Qz.Infra.Database.Params;
using Ruoyu.Study.Library.Infra.Database.Entity;
using Ruoyu.Study.Library.Infra.Database.Table;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace Ruoyu.Study.Library.Domain;

public static class LibraryBookService
{
    public static Infra.Database.Entity.LibraryBook GetDetail(string bookId)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con => GetDetail(db, con, bookId));
    }

    public static Infra.Database.Entity.LibraryBook GetDetail(DbEngine db, IDbConnection con, string bookId)
    {
        var book = db.SelectById<Infra.Database.Entity.LibraryBook>(bookId, con)
                   ?? throw new KeyNotFoundException("Book not found");
        return book;
    }

    public static List<Infra.Database.Entity.LibraryBook> Search(string keyword, string categoryId, string status,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        WhereConditions where = new WhereConditions();
        
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            where.Add(LibraryBookTable.Title, keyword, WhereOperator.Like)
                 .Or(LibraryBookTable.Author, keyword, WhereOperator.Like)
                 .Or(LibraryBookTable.Isbn, keyword, WhereOperator.Like);
        }
        
        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            where.Add(LibraryBookTable.CategoryId, categoryId);
        }
        
        if (!string.IsNullOrWhiteSpace(status))
        {
            where.Add(LibraryBookTable.Status, status);
        }

        var orderBy = new OrderByCondition(LibraryBookTable.Title);

        return DbContainer.Get().PageSelect<Infra.Database.Entity.LibraryBook>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount
        );
    }

    public static List<Infra.Database.Entity.LibraryBook> GetBooks(string categoryId, string status,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        WhereConditions where = new WhereConditions();
        
        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            where.Add(LibraryBookTable.CategoryId, categoryId);
        }
        
        if (!string.IsNullOrWhiteSpace(status))
        {
            where.Add(LibraryBookTable.Status, status);
        }

        var orderBy = new OrderByCondition(LibraryBookTable.Title);

        return DbContainer.Get().PageSelect<Infra.Database.Entity.LibraryBook>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount
        );
    }

    public static Result<Infra.Database.Entity.LibraryBook> AddOrUpdate(Infra.Database.Entity.LibraryBook book)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            var existingBook = FindExisting(db, tran, book);
            return existingBook == null
                ? Add(db, tran, book)
                : Update(db, tran, existingBook, book);
        });
    }

    public static Result<bool> Delete(string bookId)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            var where = new WhereConditions().Add(LibraryBookTable.Id, bookId);
            var result = db.Delete(LibraryBookTable.TableName, where, null, tran);
            return result == 1
                ? Result<bool>.Ok(true)
                : Result<bool>.Fail("Delete book failed");
        });
    }

    /**********************************************************************/

    private static Result<Infra.Database.Entity.LibraryBook> Add(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.LibraryBook entity)
    {
        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UpdatedAt = entity.CreatedAt;

        return db.Insert(entity, null, tran) == 1
            ? Result<Infra.Database.Entity.LibraryBook>.Ok(entity)
            : throw new Exception("Insert book failed");
    }

    private static Result<Infra.Database.Entity.LibraryBook> Update(DbEngine db, IDbTransaction tran,
        Infra.Database.Entity.LibraryBook existing, Infra.Database.Entity.LibraryBook entity)
    {
        var input = new InputValues();
        if (!string.IsNullOrWhiteSpace(entity.Title) && entity.Title != existing.Title)
        {
            input.Add(LibraryBookTable.Title, entity.Title);
        }
        if (!string.IsNullOrWhiteSpace(entity.Author) && entity.Author != existing.Author)
        {
            input.Add(LibraryBookTable.Author, entity.Author);
        }
        if (!string.IsNullOrWhiteSpace(entity.Isbn) && entity.Isbn != existing.Isbn)
        {
            input.Add(LibraryBookTable.Isbn, entity.Isbn);
        }
        if (!string.IsNullOrWhiteSpace(entity.Publisher) && entity.Publisher != existing.Publisher)
        {
            input.Add(LibraryBookTable.Publisher, entity.Publisher);
        }
        if (!string.IsNullOrWhiteSpace(entity.PublishDate) && entity.PublishDate != existing.PublishDate)
        {
            input.Add(LibraryBookTable.PublishDate, entity.PublishDate);
        }
        if (!string.IsNullOrWhiteSpace(entity.Description) && entity.Description != existing.Description)
        {
            input.Add(LibraryBookTable.Description, entity.Description);
        }
        if (!string.IsNullOrWhiteSpace(entity.CategoryId) && entity.CategoryId != existing.CategoryId)
        {
            input.Add(LibraryBookTable.CategoryId, entity.CategoryId);
        }
        if (!string.IsNullOrWhiteSpace(entity.CoverUrl) && entity.CoverUrl != existing.CoverUrl)
        {
            input.Add(LibraryBookTable.CoverUrl, entity.CoverUrl);
        }
        if (entity.PageCount != existing.PageCount)
        {
            input.Add(LibraryBookTable.PageCount, entity.PageCount);
        }
        if (!string.IsNullOrWhiteSpace(entity.Language) && entity.Language != existing.Language)
        {
            input.Add(LibraryBookTable.Language, entity.Language);
        }
        if (!string.IsNullOrWhiteSpace(entity.Status) && entity.Status != existing.Status)
        {
            input.Add(LibraryBookTable.Status, entity.Status);
        }
        if (!string.IsNullOrWhiteSpace(entity.Location) && entity.Location != existing.Location)
        {
            input.Add(LibraryBookTable.Location, entity.Location);
        }
        if (entity.DisplayOrder != existing.DisplayOrder)
        {
            input.Add(LibraryBookTable.DisplayOrder, entity.DisplayOrder);
        }
        if (entity.IsActive != existing.IsActive)
        {
            input.Add(LibraryBookTable.IsActive, entity.IsActive);
        }

        if (input.Items.Count == 0)
        {
            return Result<Infra.Database.Entity.LibraryBook>.Ok(entity);
        }
        input.Add(LibraryBookTable.UpdatedAt, DateTime.UtcNow);

        var where = new WhereConditions().Add(LibraryBookTable.Id, entity.Id);
        return db.Update(LibraryBookTable.TableName, input, where, null, tran) == 1
            ? Result<Infra.Database.Entity.LibraryBook>.Ok(entity)
            : throw new Exception("Update book failed");
    }

    private static Infra.Database.Entity.LibraryBook FindExisting(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.LibraryBook entity)
    {
        if (!string.IsNullOrWhiteSpace(entity.Id))
        {
            return db.SelectById<Infra.Database.Entity.LibraryBook>(entity.Id, null, tran);
        }

        return FindSameIsbn(db, tran, entity.Isbn);
    }

    private static Infra.Database.Entity.LibraryBook FindSameIsbn(DbEngine db, IDbTransaction tran,
        string isbn)
    {
        if (string.IsNullOrWhiteSpace(isbn))
            return null;
            
        return db.Select<Infra.Database.Entity.LibraryBook>(
            new WhereConditions().Add(LibraryBookTable.Isbn, isbn), null, null, tran).FirstOrDefault();
    }
}
