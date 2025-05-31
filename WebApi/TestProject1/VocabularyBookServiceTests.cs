using Microsoft.Extensions.Configuration;
using Microsoft.VisualStudio.TestPlatform.ObjectModel;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Qz.Infra.Database;
using Qz.Infra.Database.Condition;
using Qz.Infra.Database.Params;
using Qz.Infra.Database.SQLite;
using Ruoyu.App.Study.Service;
using Ruoyu.Domain.Study;
using Ruoyu.Infrastructure.Database;
using Ruoyu.Infrastructure.Study.Database;
using Ruoyu.Infrastructure.Study.Database.Entity.Study;
using Ruoyu.Infrastructure.Study.Database.Tables.Study;
using SixLabors.ImageSharp;
using System;
using System.Collections.Generic;
using System.Data;

namespace Ruoyu.Domain.Tests.Study
{
    [TestClass]
    public class VocabularyBookServiceTests
    {
        [TestInitialize]
        public void TestInitialize()
        {
            // 初始化数据库引擎
            var executor = new SQLiteExecutor("C:\\MyData\\Ruoyu\\Study", "User.db");
            var studyDbEngine = new StudyDbEngine(executor);
            DbContainer.Add(studyDbEngine);

            CleanData();

            // 设置测试数据
            SeedTestData();
        }

        [TestCleanup]
        public void CleanData()
        {
            var dbEngine = DbContainer.Get();

            // 清空数据但保留表结构
            dbEngine.Executor.NonQuery($"DELETE FROM {VocabularyBookEntryTable.TableName}");
            dbEngine.Executor.NonQuery($"DELETE FROM {VocabularyBookTable.TableName}");
            dbEngine.Executor.NonQuery($"DELETE FROM {VocabularyTable.TableName}");
        }

        private void SeedTestData()
        {
            var dbEngine = DbContainer.Get();

            // 添加测试词库
            var book1 = new VocabularyBookEntity
            {
                Id = "book-001",
                BookName = "小学英语词汇",
                Category = (short)BookCategory.PrimarySchool,
                CreatedAt = DateTime.UtcNow
            };

            var book2 = new VocabularyBookEntity
            {
                Id = "book-002",
                BookName = "四级考试词汇",
                Category = (short)BookCategory.CET4,
                CreatedAt = DateTime.UtcNow
            };

            dbEngine.Insert(book1);
            dbEngine.Insert(book2);

            // 添加测试单词
            var word1 = new VocabularyEntity { Id = "word-001", Word = "apple" };
            var word2 = new VocabularyEntity { Id = "word-002", Word = "banana" };
            var word3 = new VocabularyEntity { Id = "word-003", Word = "cat" };

            dbEngine.Insert(word1);
            dbEngine.Insert(word2);
            dbEngine.Insert(word3);

            // 添加测试词条
            VocabularyBookEntryService.Add(book1.Id, word1.Id, 1);
            VocabularyBookEntryService.Add(book1.Id, word2.Id, 2);
            VocabularyBookEntryService.Add(book2.Id, word3.Id, 1);
        }

        [TestMethod]
        public void Add_Book_ShouldSucceed()
        {
            // Arrange
            var newBook = new VocabularyBookEntity
            {
                BookName = "新词库",
                Category = (short)BookCategory.PrimarySchool
            };

            // Act
            var result = VocabularyBookService.Add(newBook, out var isDuplicate);

            // Assert
            Assert.IsTrue(result);
            Assert.IsFalse(isDuplicate);

            // 验证数据是否存在
            var books = DbContainer.Get().Select<VocabularyBookEntity>(null, null);
            Assert.IsTrue(books.Any(b => b.BookName == "新词库"));
        }

        [TestMethod]
        public void Add_Book_ShouldFail_WhenDuplicateName()
        {
            // Arrange
            var duplicateBook = new VocabularyBookEntity
            {
                BookName = "小学英语词汇", // 已存在
                Category = (short)BookCategory.PrimarySchool
            };

            // Act
            var result = VocabularyBookService.Add(duplicateBook, out var isDuplicate);

            // Assert
            Assert.IsFalse(result);
            Assert.IsTrue(isDuplicate);
        }

        [TestMethod]
        public void Delete_Book_ShouldSucceed_WhenNoEntries()
        {
            // Arrange - 创建一个没有词条的书
            var bookToDelete = new VocabularyBookEntity
            {
                Id = "book-to-delete",
                BookName = "待删除词库",
                Category = (short)BookCategory.PrimarySchool,
                CreatedAt = DateTime.UtcNow
            };
            DbContainer.Get().Insert(bookToDelete);

            // Act
            var result = VocabularyBookService.Delete(bookToDelete.Id);

            // Assert
            Assert.IsTrue(result);

            // 验证是否被删除
            var book = DbContainer.Get().SelectById<VocabularyBookEntity>(bookToDelete.Id);
            Assert.IsNull(book);
        }

        [TestMethod]
        public void Delete_Book_ShouldFail_WhenHasEntries()
        {
            // Arrange - 获取已添加词条的书
            var bookWithEntries = DbContainer.Get().Select<VocabularyBookEntity>(null, null)
                .First(b => b.BookName == "小学英语词汇");

            // Act
            var result = VocabularyBookService.Delete(bookWithEntries.Id);

            // Assert
            Assert.IsFalse(result);

            // 验证未被删除
            var book = DbContainer.Get().SelectById<VocabularyBookEntity>(bookWithEntries.Id);
            Assert.IsNotNull(book);
        }

        [TestMethod]
        public void Update_Book_ShouldSucceed()
        {
            // Arrange
            var bookToUpdate = DbContainer.Get().Select<VocabularyBookEntity>(null, null).First();

            var updatedBook = new VocabularyBookEntity
            {
                Id = bookToUpdate.Id,
                BookName = "更新后的名称",
                Description = "新的描述",
                Category = (short)BookCategory.JuniorHigh,
                EducationLevel = 2,
                Grade = 2
            };

            // Act
            var result = VocabularyBookService.Update(updatedBook);

            // Assert
            Assert.IsTrue(result);

            // 验证更新结果
            var book = DbContainer.Get().SelectById<VocabularyBookEntity>(bookToUpdate.Id);
            Assert.AreEqual("更新后的名称", book.BookName);
            Assert.AreEqual("新的描述", book.Description);
            Assert.AreEqual((short)BookCategory.JuniorHigh, book.Category);
            Assert.AreEqual((short)2, book.EducationLevel);
            Assert.AreEqual((short)2, book.Grade);
            Assert.IsNotNull(book.UpdatedAt);
        }

        [TestMethod]
        public void Search_Book_ShouldReturnResults()
        {
            // Act
            var results = VocabularyBookService.Search("小学", out var totalPages, out var totalCount);

            // Assert
            Assert.IsTrue(results.Count > 0);
            Assert.IsTrue(totalCount > 0);
            Assert.IsTrue(results.Any(b => b.BookName == "小学英语词汇"));
            Assert.IsFalse(results.Any(b => b.BookName == "四级考试词汇"));
        }

        [TestMethod]
        public void GetByCategory_ShouldReturnCorrectBooks()
        {
            // Act
            var primaryBooks = VocabularyBookService.GetByCategory((short)BookCategory.PrimarySchool);
            var cet4Books = VocabularyBookService.GetByCategory((short)BookCategory.CET4);

            // Assert
            Assert.AreEqual(1, primaryBooks.Count);
            Assert.AreEqual("小学英语词汇", primaryBooks[0].BookName);
            Assert.AreEqual(1, cet4Books.Count);
            Assert.AreEqual("四级考试词汇", cet4Books[0].BookName);
        }

        [TestMethod]
        public void AddWord_ShouldSucceed()
        {
            // Arrange
            var bookToAddTo = DbContainer.Get().Select<VocabularyBookEntity>(null, null)
                .First(b => b.BookName == "四级考试词汇");
            var wordToAdd = DbContainer.Get().Select<VocabularyEntity>(null, null)
                .First(w => w.Word == "apple");

            // Act
            var result = VocabularyBookEntryService.Add(bookToAddTo.Id, wordToAdd.Id, 3);

            // Assert
            Assert.IsTrue(result);

            // 验证词条存在
            var words = VocabularyBookEntryService.GetWords(bookToAddTo.Id);
            Assert.IsTrue(words.Any(w => w.Id == wordToAdd.Id));
        }

        [TestMethod]
        public void GetWords_ShouldReturnCorrectWords()
        {
            // Arrange
            var book = DbContainer.Get().Select<VocabularyBookEntity>(null, null)
                .First(b => b.BookName == "小学英语词汇");

            // Act
            var words = VocabularyBookEntryService.GetWords(book.Id);

            // Assert
            Assert.AreEqual(2, words.Count);
            Assert.IsTrue(words.Any(w => w.Word == "apple"));
            Assert.IsTrue(words.Any(w => w.Word == "banana"));
        }

        [TestMethod]
        public void RemoveWord_ShouldSucceed()
        {
            // Arrange
            var book = DbContainer.Get().Select<VocabularyBookEntity>(null, null)
                .First(b => b.BookName == "小学英语词汇");
            var wordToRemove = DbContainer.Get().Select<VocabularyEntity>(null, null)
                .First(w => w.Word == "apple");

            // Act
            var result = VocabularyBookEntryService.Remove(book.Id, wordToRemove.Id);

            // Assert
            Assert.IsTrue(result);

            // 验证词条被移除
            var words = VocabularyBookEntryService.GetWords(book.Id);
            Assert.AreEqual(1, words.Count);
            Assert.IsFalse(words.Any(w => w.Word == "apple"));
        }
    }
}