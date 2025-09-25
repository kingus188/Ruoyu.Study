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

public static class LibraryCategoryService
{
    public static Infra.Database.Entity.LibraryCategory GetDetail(string categoryId)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con => GetDetail(db, con, categoryId));
    }

    public static Infra.Database.Entity.LibraryCategory GetDetail(DbEngine db, IDbConnection con, string categoryId)
    {
        var category = db.SelectById<Infra.Database.Entity.LibraryCategory>(categoryId, con)
                        ?? throw new KeyNotFoundException("Category not found");
        return category;
    }

    public static List<Infra.Database.Entity.LibraryCategory> GetAllCategories(string parentId = null)
    {
        var db = DbContainer.Get();
        return db.Executor.Execute(con => GetAllCategories(db, con, parentId));
    }

    public static List<Infra.Database.Entity.LibraryCategory> GetAllCategories(DbEngine db, IDbConnection con, string parentId = null)
    {
        WhereConditions where = new WhereConditions();
        
        if (string.IsNullOrWhiteSpace(parentId))
        {
            where.Add(LibraryCategoryTable.ParentId, null, WhereOperator.IsNull);
        }
        else
        {
            where.Add(LibraryCategoryTable.ParentId, parentId);
        }

        var orderBy = new OrderByCondition(LibraryCategoryTable.DisplayOrder);

        return db.Select<Infra.Database.Entity.LibraryCategory>(where, orderBy, null, con);
    }

    public static Result<Infra.Database.Entity.LibraryCategory> AddOrUpdate(Infra.Database.Entity.LibraryCategory category)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            var existingCategory = FindExisting(db, tran, category);
            return existingCategory == null
                ? Add(db, tran, category)
                : Update(db, tran, existingCategory, category);
        });
    }

    public static Result<bool> Delete(string categoryId)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            // 检查是否有子分类
            var childCategories = db.Select<Infra.Database.Entity.LibraryCategory>(
                new WhereConditions().Add(LibraryCategoryTable.ParentId, categoryId), null, null, tran);
            
            if (childCategories.Any())
            {
                return Result<bool>.Fail("Cannot delete category with child categories");
            }

            // 检查是否有图书使用此分类
            var books = db.Select<Infra.Database.Entity.LibraryBook>(
                new WhereConditions().Add(LibraryBookTable.CategoryId, categoryId), null, null, tran);
            
            if (books.Any())
            {
                return Result<bool>.Fail("Cannot delete category with associated books");
            }

            var where = new WhereConditions().Add(LibraryCategoryTable.Id, categoryId);
            var result = db.Delete(LibraryCategoryTable.TableName, where, null, tran);
            return result == 1
                ? Result<bool>.Ok(true)
                : Result<bool>.Fail("Delete category failed");
        });
    }

    /**********************************************************************/

    private static Result<Infra.Database.Entity.LibraryCategory> Add(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.LibraryCategory entity)
    {
        entity.Id = Guid.NewGuid().ToString();
        entity.CreatedAt = DateTime.UtcNow;
        entity.UpdatedAt = entity.CreatedAt;

        return db.Insert(entity, null, tran) == 1
            ? Result<Infra.Database.Entity.LibraryCategory>.Ok(entity)
            : throw new Exception("Insert category failed");
    }

    private static Result<Infra.Database.Entity.LibraryCategory> Update(DbEngine db, IDbTransaction tran,
        Infra.Database.Entity.LibraryCategory existing, Infra.Database.Entity.LibraryCategory entity)
    {
        var input = new InputValues();
        if (!string.IsNullOrWhiteSpace(entity.Name) && entity.Name != existing.Name)
        {
            input.Add(LibraryCategoryTable.Name, entity.Name);
        }
        if (!string.IsNullOrWhiteSpace(entity.Description) && entity.Description != existing.Description)
        {
            input.Add(LibraryCategoryTable.Description, entity.Description);
        }
        if (!string.IsNullOrWhiteSpace(entity.ParentId) && entity.ParentId != existing.ParentId)
        {
            input.Add(LibraryCategoryTable.ParentId, entity.ParentId);
        }
        if (entity.DisplayOrder != existing.DisplayOrder)
        {
            input.Add(LibraryCategoryTable.DisplayOrder, entity.DisplayOrder);
        }
        if (entity.Status != existing.Status)
        {
            input.Add(LibraryCategoryTable.Status, entity.Status);
        }
        if (!string.IsNullOrWhiteSpace(entity.IconUrl) && entity.IconUrl != existing.IconUrl)
        {
            input.Add(LibraryCategoryTable.IconUrl, entity.IconUrl);
        }

        if (input.Items.Count == 0)
        {
            return Result<Infra.Database.Entity.LibraryCategory>.Ok(entity);
        }
        input.Add(LibraryCategoryTable.UpdatedAt, DateTime.UtcNow);

        var where = new WhereConditions().Add(LibraryCategoryTable.Id, entity.Id);
        return db.Update(LibraryCategoryTable.TableName, input, where, null, tran) == 1
            ? Result<Infra.Database.Entity.LibraryCategory>.Ok(entity)
            : throw new Exception("Update category failed");
    }

    private static Infra.Database.Entity.LibraryCategory FindExisting(DbEngine db, IDbTransaction tran, 
        Infra.Database.Entity.LibraryCategory entity)
    {
        if (!string.IsNullOrWhiteSpace(entity.Id))
        {
            return db.SelectById<Infra.Database.Entity.LibraryCategory>(entity.Id, null, tran);
        }

        return FindSameName(db, tran, entity.Name, entity.ParentId);
    }

    private static Infra.Database.Entity.LibraryCategory FindSameName(DbEngine db, IDbTransaction tran,
        string name, string parentId)
    {
        var where = new WhereConditions().Add(LibraryCategoryTable.Name, name);
        if (string.IsNullOrWhiteSpace(parentId))
        {
            where.Add(LibraryCategoryTable.ParentId, null, WhereOperator.IsNull);
        }
        else
        {
            where.Add(LibraryCategoryTable.ParentId, parentId);
        }

        return db.Select<Infra.Database.Entity.LibraryCategory>(where, null, null, tran).FirstOrDefault();
    }
}
