using System.Data;
using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Threading.Channels;
using System.Xml.Linq;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace DB3
{
    internal class Program
    {
        static void Main(string[] args)
        {
            /* ============================================================
               CompanyDB.sql
               COMPANY database — built from the ER diagram and relational
               mapping (Figure 9.2, Elmasri/Navathe-style COMPANY schema).

               Part 1  Database & table creation
               Part 2  Referential integrity & constraints (folded into
                       the CREATE TABLE / ALTER TABLE statements below)
               Part 3  CRUD demonstration (INSERT / UPDATE / DELETE)
               ============================================================ */

            /* ============================================================
               PART 1 — DATABASE CREATION
               ============================================================ */
            CREATE DATABASE CompanyDB;
            GO

            USE CompanyDB;
            GO

            /* ============================================================
               PART 1 & 2 — TABLE CREATION WITH CONSTRAINTS

               Note on the circular reference: EMPLOYEE.Dno -> DEPARTMENT
               and DEPARTMENT.Mgr_ssn -> EMPLOYEE reference each other.
               DEPARTMENT is created first with Mgr_ssn as a plain nullable
               column, EMPLOYEE is created next with its FKs, then the
               DEPARTMENT -> EMPLOYEE foreign key is added with ALTER TABLE.
               ============================================================ */

            -- DEPARTMENT-------------------------------------------------- -
            CREATE TABLE Department(
                Dnumber INT           NOT NULL,
                Dname VARCHAR(50)   NOT NULL,
                Mgr_ssn            CHAR(9)       NULL,        --(0, 1) participation: a dept may not have a manager assigned yet
                Mgr_start_date     DATE NULL,
                NumberOfEmployees  INT NOT NULL DEFAULT 0,  --derived attribute, maintained by trigger below
    CONSTRAINT PK_Department PRIMARY KEY(Dnumber),
    CONSTRAINT UQ_Department_Name UNIQUE(Dname),
    CONSTRAINT CHK_Department_EmpCount CHECK(NumberOfEmployees >= 0)
);
            GO

            -- DEPT_LOCATIONS(multivalued attribute Locations, normalized)--
CREATE TABLE Dept_Locations(
    Dnumber     INT           NOT NULL,
    Dlocation   VARCHAR(50)   NOT NULL,
    CONSTRAINT PK_Dept_Locations PRIMARY KEY(Dnumber, Dlocation),
    CONSTRAINT FK_DeptLocations_Department FOREIGN KEY(Dnumber)
        REFERENCES Department(Dnumber)
        ON DELETE CASCADE-- deleting a department removes its location rows
);
            GO

            -- EMPLOYEE------------------------------------------------------ -
            CREATE TABLE Employee(
                Ssn CHAR(9)        NOT NULL,
                Fname      VARCHAR(30)    NOT NULL,
                Minit      CHAR(1)        NULL,
    Lname VARCHAR(30)    NOT NULL,
    Address    VARCHAR(100)   NULL,
    Sex CHAR(1)        NOT NULL,
    Bdate      DATE NULL,
    Salary     DECIMAL(10, 2)  NOT NULL,
    Super_ssn  CHAR(9)        NULL,       --(0, N) supervisor / (0, 1) supervisee: self - referencing FK, nullable(top manager has none)
    Dno INT            NOT NULL,   --(1, 1) total participation: every employee must belong to a department
    CONSTRAINT PK_Employee PRIMARY KEY(Ssn),
    CONSTRAINT CHK_Employee_Sex CHECK(Sex IN ('M','F')),
    CONSTRAINT CHK_Employee_Salary CHECK(Salary > 0),
    CONSTRAINT FK_Employee_Supervisor FOREIGN KEY(Super_ssn)
        REFERENCES Employee(Ssn)
        ON DELETE SET NULL,   -- if a supervisor is removed, subordinates simply lose that link(self - ref FKs can't use CASCADE in SQL Server)
    CONSTRAINT FK_Employee_Department FOREIGN KEY(Dno)
        REFERENCES Department(Dnumber)
        ON DELETE NO ACTION-- a department with employees can't be dropped until they're reassigned / removed first
);
            GO

            -- Now that EMPLOYEE exists, add the DEPARTMENT -> EMPLOYEE manager FK
            ALTER TABLE Department
    ADD CONSTRAINT FK_Department_Manager FOREIGN KEY(Mgr_ssn)
        REFERENCES Employee(Ssn)
        ON DELETE SET NULL; -- if the manager is removed, the department just becomes unmanaged, not deleted
GO

-- PROJECT----------------------------------------------------------
CREATE TABLE Project(
    Pnumber     INT           NOT NULL,
    Pname       VARCHAR(50)   NOT NULL,
    Plocation   VARCHAR(50)   NULL,
    Dnum        INT           NOT NULL, --(1, 1) total participation: every project has exactly one controlling department
    CONSTRAINT PK_Project PRIMARY KEY(Pnumber),
    CONSTRAINT UQ_Project_Name UNIQUE(Pname),
    CONSTRAINT FK_Project_Department FOREIGN KEY(Dnum)
        REFERENCES Department(Dnumber)
        ON DELETE NO ACTION
);
            GO

            -- WORKS_ON(M: N junction, Employee <->Project, with Hours)--------
CREATE TABLE Works_On(
    Essn   CHAR(9)       NOT NULL,
    Pno    INT           NOT NULL,
    Hours  DECIMAL(5, 1)  NOT NULL,
    CONSTRAINT PK_Works_On PRIMARY KEY(Essn, Pno),
    CONSTRAINT CHK_WorksOn_Hours CHECK(Hours > 0),
    CONSTRAINT FK_WorksOn_Employee FOREIGN KEY(Essn)
        REFERENCES Employee(Ssn)
        ON DELETE CASCADE, --an employee's work assignments are meaningless once the employee is gone
    CONSTRAINT FK_WorksOn_Project FOREIGN KEY(Pno)
        REFERENCES Project(Pnumber)
        ON DELETE CASCADE-- likewise if the project itself is removed
);
            GO

            -- DEPENDENT(weak entity: owner's Ssn + partial key Dependent_name) --
            CREATE TABLE Dependent(
                Essn             CHAR(9)       NOT NULL,
                Dependent_name   VARCHAR(30)   NOT NULL, -- partial key
                Sex              CHAR(1)       NULL,
    Bdate DATE          NULL,
    Relationship VARCHAR(20)   NULL,
    CONSTRAINT PK_Dependent PRIMARY KEY(Essn, Dependent_name),
    CONSTRAINT CHK_Dependent_Sex CHECK(Sex IN ('M','F') OR Sex IS NULL),
    CONSTRAINT FK_Dependent_Employee FOREIGN KEY(Essn)
        REFERENCES Employee(Ssn)
        ON DELETE CASCADE-- a dependent cannot exist without its owning employee(identifying relationship)
);
GO

/* ------------------------------------------------------------
   Trigger to keep Department.NumberOfEmployees (a derived
   attribute) in sync whenever employees are hired, fired, or
   transferred between departments.
   ------------------------------------------------------------ */
CREATE TRIGGER trg_UpdateDeptEmployeeCount
ON Employee
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE d
    SET NumberOfEmployees = (SELECT COUNT(*) FROM Employee e WHERE e.Dno = d.Dnumber)
    FROM Department d
    WHERE d.Dnumber IN(SELECT Dno FROM inserted UNION SELECT Dno FROM deleted);
        END;
GO

/* ============================================================
   PART 3 — CRUD OPERATIONS
   ============================================================ */

/* ---------- INSERTS (5 required, + 1 supporting) ---------- */

-- INSERT 1: Department(manager assigned NULL for now; set after employees exist)
INSERT INTO Department(Dnumber, Dname, Mgr_ssn, Mgr_start_date) VALUES
    (1, 'Research', NULL, NULL),
    (2, 'Administration', NULL, NULL),
    (3, 'Headquarters',   NULL, NULL),
    (4, 'Temporary',      NULL, NULL);  -- used later to demonstrate a clean department delete

--Supporting insert: Dept_Locations(multivalued Locations attribute)
INSERT INTO Dept_Locations(Dnumber, Dlocation) VALUES
    (1, 'Houston'),
    (1, 'Sugarland'),
    (2, 'Stafford'),
    (3, 'Houston');

-- INSERT 2: Employee(includes a top manager, a supervisor/supervisee pair,
-- and one employee who will end up with dependents + a Works_On record)
INSERT INTO Employee(Ssn, Fname, Minit, Lname, Address, Sex, Bdate, Salary, Super_ssn, Dno) VALUES
    ('111111111', 'James',  'E', 'Borg',    '450 Stone, Houston, TX',  'M', '1957-11-10', 55000.00, NULL,        3),
    ('222222222', 'Franklin','T','Wong',    '638 Voss, Houston, TX',   'M', '1965-12-08', 40000.00, '111111111', 1),
    ('333333333', 'Alicia', 'J', 'Zelaya',  '3321 Castle, Spring, TX', 'F', '1968-01-19', 25000.00, '111111111', 2),
    ('444444444', 'John',   'B', 'Smith',   '731 Fondren, Houston, TX','M', '1980-06-01', 30000.00, '222222222', 1),
    ('555555555', 'Joyce',  'A', 'English', '5631 Rice, Houston, TX',  'F', '1985-07-31', 25000.00, '222222222', 1),
    ('666666666', 'Ahmad',  'V', 'Jabbar',  '980 Dallas, Houston, TX', 'M', '1979-03-29', 25000.00, '111111111', 4);

-- Bootstrap step(not one of the 5 required updates): now that employees
-- exist, assign each department's manager.
UPDATE Department SET Mgr_ssn = '111111111', Mgr_start_date = '2015-01-01' WHERE Dnumber = 3; -- Borg manages Headquarters
UPDATE Department SET Mgr_ssn = '222222222', Mgr_start_date = '2019-05-22' WHERE Dnumber = 1; -- Franklin manages Research
UPDATE Department SET Mgr_ssn = '333333333', Mgr_start_date = '2017-09-15' WHERE Dnumber = 2; -- Alicia manages Administration

-- INSERT 3: Project
INSERT INTO Project(Pnumber, Pname, Plocation, Dnum) VALUES
    (1, 'ProductX',    'Bellaire',  1),
    (2, 'ProductY',    'Sugarland', 1),
    (3, 'Newbenefits', 'Stafford',  2);

-- INSERT 4: Works_On
INSERT INTO Works_On(Essn, Pno, Hours) VALUES
    ('444444444', 1, 32.5),
    ('222222222', 1, 20.0),
    ('555555555', 2, 10.0);

-- INSERT 5: Dependent(one entered with a data-entry mistake, corrected in Part 3 UPDATE 5 below)
INSERT INTO Dependent(Essn, Dependent_name, Sex, Bdate, Relationship) VALUES
    ('444444444', 'Alice',    'F', '2005-04-05', 'Daughter'),
    ('444444444', 'Theodore', 'M', '2008-10-25', 'Daughter'); -- intentional mistake, fixed below

/* ---------- UPDATES (5 required, each a different kind of change) ---------- */

--UPDATE 1: give an employee a raise
UPDATE Employee
SET Salary = Salary * 1.10
WHERE Ssn = '444444444';   -- John Smith gets a 10 % raise

-- UPDATE 2: reassign an employee to a new department
UPDATE Employee
SET Dno = 2
WHERE Ssn = '666666666';   -- Ahmad Jabbar moves from Temporary to Administration
                            -- (Department 4 is now empty, used below in DELETE 2)

-- UPDATE 3: change a project's location
UPDATE Project
SET Plocation = 'Houston'
WHERE Pnumber = 3;         -- Newbenefits project relocates to Houston

-- UPDATE 4: update hours worked
UPDATE Works_On
SET Hours = 25.0
WHERE Essn = '444444444' AND Pno = 1;   -- John Smith's hours on ProductX adjusted

-- UPDATE 5: correct a dependent's relationship (fixing the data-entry mistake above)
UPDATE Dependent
SET Relationship = 'Son'
WHERE Essn = '444444444' AND Dependent_name = 'Theodore';

/* ---------- DELETES (2 required, demonstrating referential integrity) ---------- */

-- DELETE 1: remove an employee who has Dependents AND a Works_On record.
-- Employee.Ssn is referenced by Dependent.Essn (ON DELETE CASCADE) and
-- Works_On.Essn(ON DELETE CASCADE), so both of John Smith's dependent
-- rows and his Works_On row are removed automatically along with him.
-- (He supervises no one, so no Super_ssn cleanup is triggered here.)
DELETE FROM Employee
WHERE Ssn = '444444444';

-- DELETE 2: remove a department that no longer has any employees.
-- Employee.Dno uses ON DELETE NO ACTION, so SQL Server would reject this
-- delete outright if any employee still pointed at Dnumber = 4-- e.g.:
--   DELETE FROM Department WHERE Dnumber = 4;  -- would fail before UPDATE 2 above
-- Because UPDATE 2 already reassigned Ahmad Jabbar out of Department 4,
-- it is now empty and can be deleted cleanly; its Dept_Locations rows
-- (none exist for Dnumber 4 in this dataset) would also cascade if present.
DELETE FROM Department
WHERE Dnumber = 4;

/* ============================================================
   SELF-CHECK NOTES (see PDF task sheet)
   - Script creates DB/tables in dependency order, resolving the
     Department<->Employee circular FK with ALTER TABLE.
   - All INSERT FK values (Dno, Super_ssn, Dnum, Essn, Pno, Mgr_ssn)
     reference rows already committed earlier in the script.
   - DELETE 1 relies on CASCADE (Dependent, Works_On); DELETE 2
     relies on the prior UPDATE emptying Department 4 first,
     since Employee.Dno is NO ACTION and would otherwise block it.
   - Tested logically against SQL Server cascade-path rules: no
     table is reachable via two different cascade delete paths,
     and the self-referencing Super_ssn FK uses SET NULL rather
     than CASCADE (SQL Server disallows CASCADE on self-referencing FKs).
   ============================================================ */        }
}
}
