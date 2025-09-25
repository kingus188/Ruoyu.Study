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

public static class LibraryBorrowRecordService
{
    public static Result<Infra.Database.Entity.LibraryBorrowRecord> BorrowBook(string bookId, string userId, int days, string notes = null)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            // 检查图书是否存在且可借阅
            var book = db.SelectById<Infra.Database.Entity.LibraryBook>(bookId, null, tran);
            if (book == null)
            {
                return Result<Infra.Database.Entity.LibraryBorrowRecord>.Fail("Book not found");
            }

            if (book.Status != "available")
            {
                return Result<Infra.Database.Entity.LibraryBorrowRecord>.Fail("Book is not available for borrowing");
            }

            // 检查用户是否已经借阅了这本书
            var existingBorrow = db.Select<Infra.Database.Entity.LibraryBorrowRecord>(
                new WhereConditions()
                    .Add(LibraryBorrowRecordTable.BookId, bookId)
                    .Add(LibraryBorrowRecordTable.UserId, userId)
                    .Add(LibraryBorrowRecordTable.Status, "borrowed"), null, null, tran).FirstOrDefault();

            if (existingBorrow != null)
            {
                return Result<Infra.Database.Entity.LibraryBorrowRecord>.Fail("User has already borrowed this book");
            }

            // 创建借阅记录
            var borrowRecord = new Infra.Database.Entity.LibraryBorrowRecord
            {
                Id = Guid.NewGuid().ToString(),
                BookId = bookId,
                UserId = userId,
                BorrowDate = DateTime.UtcNow,
                DueDate = DateTime.UtcNow.AddDays(days),
                Status = "borrowed",
                Notes = notes,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            var insertResult = db.Insert(borrowRecord, null, tran);
            if (insertResult != 1)
            {
                return Result<Infra.Database.Entity.LibraryBorrowRecord>.Fail("Failed to create borrow record");
            }

            // 更新图书状态
            var updateInput = new InputValues()
                .Add(LibraryBookTable.Status, "borrowed")
                .Add(LibraryBookTable.UpdatedAt, DateTime.UtcNow);
            var updateWhere = new WhereConditions().Add(LibraryBookTable.Id, bookId);
            var updateResult = db.Update(LibraryBookTable.TableName, updateInput, updateWhere, null, tran);

            if (updateResult != 1)
            {
                return Result<Infra.Database.Entity.LibraryBorrowRecord>.Fail("Failed to update book status");
            }

            return Result<Infra.Database.Entity.LibraryBorrowRecord>.Ok(borrowRecord);
        });
    }

    public static Result<bool> ReturnBook(string recordId, string notes = null)
    {
        var db = DbContainer.Get();
        return db.Executor.Transaction(tran =>
        {
            // 获取借阅记录
            var record = db.SelectById<Infra.Database.Entity.LibraryBorrowRecord>(recordId, null, tran);
            if (record == null)
            {
                return Result<bool>.Fail("Borrow record not found");
            }

            if (record.Status != "borrowed")
            {
                return Result<bool>.Fail("Book is not currently borrowed");
            }

            // 更新借阅记录
            var recordInput = new InputValues()
                .Add(LibraryBorrowRecordTable.ReturnDate, DateTime.UtcNow)
                .Add(LibraryBorrowRecordTable.Status, "returned")
                .Add(LibraryBorrowRecordTable.UpdatedAt, DateTime.UtcNow);
            
            if (!string.IsNullOrWhiteSpace(notes))
            {
                recordInput.Add(LibraryBorrowRecordTable.Notes, notes);
            }

            var recordWhere = new WhereConditions().Add(LibraryBorrowRecordTable.Id, recordId);
            var recordResult = db.Update(LibraryBorrowRecordTable.TableName, recordInput, recordWhere, null, tran);

            if (recordResult != 1)
            {
                return Result<bool>.Fail("Failed to update borrow record");
            }

            // 更新图书状态为可用
            var bookInput = new InputValues()
                .Add(LibraryBookTable.Status, "available")
                .Add(LibraryBookTable.UpdatedAt, DateTime.UtcNow);
            var bookWhere = new WhereConditions().Add(LibraryBookTable.Id, record.BookId);
            var bookResult = db.Update(LibraryBookTable.TableName, bookInput, bookWhere, null, tran);

            if (bookResult != 1)
            {
                return Result<bool>.Fail("Failed to update book status");
            }

            return Result<bool>.Ok(true);
        });
    }

    public static List<Infra.Database.Entity.LibraryBorrowRecord> GetBorrowRecords(string bookId, string userId, string status,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        WhereConditions where = new WhereConditions();
        
        if (!string.IsNullOrWhiteSpace(bookId))
        {
            where.Add(LibraryBorrowRecordTable.BookId, bookId);
        }
        
        if (!string.IsNullOrWhiteSpace(userId))
        {
            where.Add(LibraryBorrowRecordTable.UserId, userId);
        }
        
        if (!string.IsNullOrWhiteSpace(status))
        {
            where.Add(LibraryBorrowRecordTable.Status, status);
        }

        var orderBy = new OrderByCondition(LibraryBorrowRecordTable.BorrowDate, OrderDirection.Desc);

        return DbContainer.Get().PageSelect<Infra.Database.Entity.LibraryBorrowRecord>(
            where, orderBy,
            new PageParam { PageNumber = page, PageSize = size },
            out totalPages, out totalCount
        );
    }

    public static List<Infra.Database.Entity.LibraryBorrowRecord> GetUserBorrowHistory(string userId, string status,
        out int totalPages, out int totalCount, 
        int page = 1, int size = 20)
    {
        return GetBorrowRecords(null, userId, status, out totalPages, out totalCount, page, size);
    }
}
