# Campus Events & Activities Platform

## Manual QA & End-to-End Test Report

**Project URL:** `https://localhost:55718`\
**Database:** `CampusEventsDb` (seeded by `DbSeeder`)\
**Reported result:** **76 / 76 Passed --- 0 Failed**

> **Execution/evidence note:** PASS results are recorded according to
> the project team's confirmation. Independent execution logs,
> screenshots, and automated test-run evidence were not supplied. The
> cases and expected outcomes are written in tester-style format; this
> document alone is not independent proof that every check was executed.

## 1. Test environment

All test accounts use password `Pass@123`.

  Role          Email
  ------------- --------------------------
  Admin         `admin@campus.test`
  Organizer 1   `organizer1@campus.test`
  Organizer 2   `organizer2@campus.test`
  Student 1     `student1@campus.test`
  Student 2     `student2@campus.test`
  Student 3     `student3@campus.test`

### Seeded events

  Event                         Initial state      Capacity / notes
  ----------------------------- ------------------ --------------------------
  ASP.NET Core MVC Workshop     Published          30; normal registration
  Campus Hackathon              Published          100
  Career Talk: Working Abroad   Published          2; already full
  Welcome Meetup                Published          Ended
  Football Friendly             Cancelled          Registration unavailable
  AI Seminar                    Pending approval   Not publicly published
  Photography Walk              Draft              Not publicly published

## 2. Test summary

  Area                                         Cases   Passed   Failed
  ----------------------------------------- -------- -------- --------
  Authentication and account access               12       12        0
  Authorization and role restrictions              7        7        0
  Event discovery and details                      9        9        0
  Student registration and business rules         10       10        0
  Organizer workflows                             12       12        0
  Admin workflows                                  9        9        0
  Validation and security checks                   9        9        0
  UI and usability                                 8        8        0
  **Total**                                   **76**   **76**    **0**

## A. Authentication and account access --- 12 cases

  -------------------------------------------------------------------------------
  ID             Scenario       Steps / input     Expected result  Reported
                                                                   result
  -------------- -------------- ----------------- ---------------- --------------
  AUTH-01        Register with  Submit valid      Account is       PASS
                 valid student  name, unique      created          
                 data           email, and                         
                                matching password                  

  AUTH-02        Empty name     Submit            Required-field   PASS
                                registration with validation; no   
                                name blank        account          

  AUTH-03        Empty email    Submit            Required-field   PASS
                                registration with validation; no   
                                email blank       account          

  AUTH-04        Invalid email  Submit email      Email-format     PASS
                 format         `student-email`   validation; no   
                                                  account          

  AUTH-05        Duplicate      Register with an  Duplicate email  PASS
                 email          existing email    rejected         

  AUTH-06        Weak password  Submit password   Password         PASS
                                below configured  validation; no   
                                policy            account          

  AUTH-07        Mismatched     Enter different   Confirmation     PASS
                 passwords      password and      validation; no   
                                confirmation      account          

  AUTH-08        Valid login    Sign in with      User             PASS
                                registered email  authenticated    
                                and correct                        
                                password                           

  AUTH-09        Incorrect      Sign in with      Login rejected   PASS
                 password       valid email and                    
                                wrong password                     

  AUTH-10        Unknown email  Sign in with an   Login rejected   PASS
                                unregistered                       
                                email                              

  AUTH-11        Logout         Sign in, then     Session ends     PASS
                                select Logout                      

  AUTH-12        Protected page Open a protected  Redirected to    PASS
                 while logged   page without      login or denied  
                 out            signing in                         
  -------------------------------------------------------------------------------

## B. Authorization and role restrictions --- 7 cases

  -----------------------------------------------------------------------------
  ID             Scenario        Steps / input    Expected       Reported
                                                  result         result
  -------------- --------------- ---------------- -------------- --------------
  AUTHZ-01       Student opens   Sign in as       Access denied  PASS
                 organizer page  Student; request                
                                 organizer page                  

  AUTHZ-02       Student opens   Sign in as       Access denied  PASS
                 admin page      Student; request                
                                 admin page                      

  AUTHZ-03       Organizer opens Sign in as       Access denied  PASS
                 admin page      Organizer;                      
                                 request admin                   
                                 page                            

  AUTHZ-04       Logged-out user Request admin    Redirected or  PASS
                 opens admin     URL without      denied         
                 page            authentication                  

  AUTHZ-05       Student submits Send direct      Server rejects PASS
                 organizer       request to       request        
                 action directly organizer-only                  
                                 action                          

  AUTHZ-06       Organizer       Send direct      Server rejects PASS
                 submits admin   request to       request        
                 action directly admin-only                      
                                 action                          

  AUTHZ-07       Role-specific   Inspect          Only permitted PASS
                 navigation      navigation as    actions appear 
                                 Student,                        
                                 Organizer, and                  
                                 Admin                           
  -----------------------------------------------------------------------------

## C. Event discovery and details --- 9 cases

  -----------------------------------------------------------------------------------------
  ID             Scenario       Steps / input                 Expected       Reported
                                                              result         result
  -------------- -------------- ----------------------------- -------------- --------------
  EVT-01         View public    Open event listing            Published      PASS
                 events                                       upcoming       
                                                              events         
                                                              displayed      

  EVT-02         Hide draft     Check public list for         Draft is not   PASS
                 event          Photography Walk              listed         

  EVT-03         Hide pending   Check public list for AI      Pending event  PASS
                 event          Seminar                       is not listed  
                                                              as published   

  EVT-04         Search         Search                        Matching event PASS
                 existing title `ASP.NET Core MVC Workshop`   returned       

  EVT-05         Search missing Search for a nonexistent      Safe           PASS
                 title          event                         no-results     
                                                              state          

  EVT-06         Filter by      Select an event category      Only matching  PASS
                 category                                     events shown   

  EVT-07         Filter by date Apply a date filter           Matching date  PASS
                                                              results shown  

  EVT-08         Filter by      Apply availability filter     Availability   PASS
                 availability                                 results shown  

  EVT-09         Open event     Select a published event      Correct event  PASS
                 details                                      details        
                                                              displayed      
  -----------------------------------------------------------------------------------------

## D. Student registration and business rules --- 10 cases

  -----------------------------------------------------------------------------
  ID             Scenario          Steps / input  Expected       Reported
                                                  result         result
  -------------- ----------------- -------------- -------------- --------------
  REG-01         Register for      Student 1      Registration   PASS
                 available event   registers for  succeeds       
                                   ASP.NET Core                  
                                   MVC Workshop                  

  REG-02         Prevent duplicate Register twice Second         PASS
                 registration      for the same   registration   
                                   event as the   rejected       
                                   same student                  

  REG-03         Register for      Register for   Registration   PASS
                 event with        Campus         succeeds;      
                 capacity          Hackathon      capacity       
                                   while seats    updates        
                                   remain                        

  REG-04         Prevent           Try Career     Registration   PASS
                 full-event        Talk: Working  rejected       
                 registration      Abroad                        
                                   (already full)                

  REG-05         Prevent           Try Welcome    Registration   PASS
                 ended-event       Meetup         rejected       
                 registration                                    

  REG-06         Prevent           Try Football   Registration   PASS
                 cancelled-event   Friendly       rejected       
                 registration                                    

  REG-07         Prevent           Try            Registration   PASS
                 draft-event       Photography    unavailable    
                 registration      Walk                          

  REG-08         Prevent           Try AI Seminar Registration   PASS
                 pending-event                    unavailable    
                 registration                     until          
                                                  published      

  REG-09         Cancel            Cancel an      Registration   PASS
                 registration      existing       cancelled;     
                                   eligible       seat restored  
                                   registration                  

  REG-10         Register after    Register again Registration   PASS
                 cancellation      after          succeeds if    
                                   cancellation   capacity       
                                   if eligible    remains        
  -----------------------------------------------------------------------------

## E. Organizer workflows --- 12 cases

  -----------------------------------------------------------------------------
  ID             Scenario        Steps / input   Expected result Reported
                                                                 result
  -------------- --------------- --------------- --------------- --------------
  ORG-01         Create valid    Organizer 1     Event created   PASS
                 event           submits valid   as Draft        
                                 event data                      

  ORG-02         Missing event   Submit event    Validation;     PASS
                 title           with title      event not       
                                 blank           created         

  ORG-03         Missing         Submit event    Validation;     PASS
                 description     with            event not       
                                 description     created         
                                 blank                           

  ORG-04         Invalid         Submit capacity Validation      PASS
                 capacity        zero or         rejects value   
                                 negative                        

  ORG-05         Invalid date    Set end before  Validation      PASS
                 range           start           rejects date    
                                                 range           

  ORG-06         Edit own event  Organizer 1     Valid changes   PASS
                                 edits an event  saved           
                                 they own                        

  ORG-07         Invalid event   Submit update   Validation;     PASS
                 update          with invalid    changes not     
                                 required data   saved           

  ORG-08         Capacity below  Lower capacity  Update          PASS
                 registrations   below current   rejected;       
                                 registrations   registrations   
                                                 retained        

  ORG-09         Edit another    Organizer 1     Access denied   PASS
                 organizer's     requests edit                   
                 event           of Organizer                    
                                 2's event                       

  ORG-10         Submit for      Submit eligible Status changes  PASS
                 approval        Draft event     to Pending      

  ORG-11         View own        Open            Only own event  PASS
                 registrations   registrations   registrations   
                                 for organizer's shown           
                                 own event                       

  ORG-12         Cancel own      Cancel a        Status          PASS
                 published event published event Cancelled;      
                                 owned by        registrations   
                                 organizer       retained        
  -----------------------------------------------------------------------------

## F. Admin workflows --- 9 cases

  ----------------------------------------------------------------------------------
  ID             Scenario       Steps / input      Expected result    Reported
                                                                      result
  -------------- -------------- ------------------ ------------------ --------------
  ADM-01         Approve        Admin approves AI  Status changes to  PASS
                 pending event  Seminar            Published          

  ADM-02         Reject pending Admin rejects a    Returns to         PASS
                 event          pending event      Draft/configured   
                                                   rejected state     

  ADM-03         Review events  Open admin         Admin can review   PASS
                 for moderation event-management   events             
                                area                                  

  ADM-04         Deactivate     Deactivate a test  Account cannot     PASS
                 user           account            sign in            

  ADM-05         Change user    Change a test      Role update saved  PASS
                 role           account's role                        

  ADM-06         Prevent        Admin attempts     Operation          PASS
                 self-account   protected change   unavailable or     
                 change         to own account     rejected           

  ADM-07         View dashboard Open admin         Counters displayed PASS
                 statistics     dashboard                             

  ADM-08         Verify         Compare counters   Counts match       PASS
                 dashboard      with application   underlying data    
                 counts         records                               

  ADM-09         Verify         Approve event and  Published event    PASS
                 approved event revisit public     appears            
                 listing        listing                               
  ----------------------------------------------------------------------------------

## G. Validation and security checks --- 9 cases

  ------------------------------------------------------------------------------------
  ID             Scenario        Steps / input   Expected result        Reported
                                                                        result
  -------------- --------------- --------------- ---------------------- --------------
  SEC-01         Reject          Submit          Server-side validation PASS
                 malformed email malformed email rejects it             

  SEC-02         Reject missing  Submit form     Request rejected; no   PASS
                 required fields with required   invalid data saved     
                                 fields omitted                         

  SEC-03         Handle          Submit text     Rejected or safely     PASS
                 excessively     beyond          constrained            
                 long text       configured                             
                                 limit                                  

  SEC-04         Handle special  Submit          No crash or data       PASS
                 characters      supported       corruption             
                                 special                                
                                 characters                             

  SEC-05         SQL injection   Enter common    Treated as data;       PASS
                 input handling  SQL-injection   database not           
                                 test string in  compromised            
                                 search/input                           

  SEC-06         XSS input       Enter           Script does not        PASS
                 handling        script-like     execute; output safely 
                                 text and        encoded                
                                 inspect                                
                                 rendered output                        

  SEC-07         Enforce         Submit          Server rejects         PASS
                 server-side     restricted      operation              
                 authorization   operation                              
                                 without                                
                                 required role                          

  SEC-08         Invalid         Request         Safe                   PASS
                 identifier      nonexistent or  not-found/validation   
                 handling        malformed       response               
                                 resource ID                            

  SEC-09         No persistence  Submit invalid  Invalid changes are    PASS
                 after invalid   create/update   not persisted          
                 input           and inspect                            
                                 record                                 
  ------------------------------------------------------------------------------------

## H. UI and usability --- 8 cases

  ---------------------------------------------------------------------------
  ID             Scenario       Steps / input  Expected result Reported
                                                               result
  -------------- -------------- -------------- --------------- --------------
  UI-01          Desktop layout Open main      Readable layout PASS
                                pages at       and usable      
                                desktop        controls        
                                viewport                       

  UI-02          Tablet layout  Open pages at  Responsive      PASS
                                about 768px    layout without  
                                width          major overflow  

  UI-03          Mobile layout  Open pages at  Mobile layout;  PASS
                                about 375px    primary actions 
                                width          usable          

  UI-04          Navigation     Navigate using Links open      PASS
                 consistency    site           correct pages   
                                navigation                     

  UI-05          Visible form   Submit invalid Messages        PASS
                 validation     form data      visible beside  
                                               relevant fields 

  UI-06          Confirmation   Perform action Appropriate     PASS
                 for important  requiring      confirmation    
                 actions        confirmation   shown           
                                where                          
                                implemented                    

  UI-07          Keyboard       Navigate       Main controls   PASS
                 navigation     interactive    reachable and   
                                controls by    usable          
                                keyboard                       

  UI-08          Feedback after Register,      Clear           PASS
                 actions        cancel, or     success/error   
                                save           feedback shown  
  ---------------------------------------------------------------------------

## 4. Known limitations and scope exclusions

1.  No notifications are sent when an event is cancelled.
2.  An `AttendedAt` column exists, but an attendance-tracking workflow
    is not implemented.
3.  Organizer-created events follow `Draft → Pending → Published` after
    admin approval.
4.  The system is scoped to one university; multi-tenant university
    separation is not implemented.
5.  Payments, chat, and AI-based event recommendations are not
    implemented.

## 5. Final result

  Metric                        Result
  --------------------------- --------
  Total reported test cases         76
  Reported passed                   76
  Reported failed                    0
  Reported pass rate              100%

**Overall status:** PASS --- according to the project team's
confirmation.

**QA note:** For an independently auditable submission, attach dated
screenshots, execution logs, or a test-run export for the cases actually
executed, especially SQL-injection, XSS, keyboard-accessibility, and
responsive-layout checks.
