# BF-FACTORY-REGISTRY-GATE-01 · Kiểm hợp đồng registry

Intent là lưu remediation thực tế trong `tasks/tasks.json` và giữ kết quả lịch sử. [Task registry policy](../../../tasks/README.md) cho phép TODO, IN_PROGRESS, BLOCKED, DONE. Test `TaskRegistry_AllTasksAreDoneWithValidContracts` đỏ ở bản có backlog đúng schema vì mặc định mọi record phải DONE. Sửa gate kiểm giới hạn thực tế, mỗi contract, trạng thái, ID và DAG. Không thay giao diện taskctl hoặc source của TaskQueue.

| Case | Expected |
|---|---|
| RG-01 | Registry có cả historical DONE và remediation còn mở. Gate pass nếu status nằm trong vocabulary cố định, task ID duy nhất và file spec canonical có thật. |
| RG-02 | Duplicate ID, duplicate dependency, unknown dependency hoặc cyclic dependency. Gate fail. |
| RG-03 | DONE mà dependency chưa DONE, contract rỗng hoặc không resolve trong checkout. Gate fail. |

Owner: Engine quality suite. `ArchitectureAndContractTests.cs` đọc registry JSON đã versioned, không chạy DB, không tự ghi approval. Scope đúng một test fixture plus doc. Reuse System.Text.Json và xUnit/FluentAssertions có sẵn. So với bỏ hẳn assertion status, kiểm vocabulary và graph vẫn bảo vệ semantics hợp đồng. Chạy test filter `FullyQualifiedName~TaskRegistry_UsesValidContractsAndAcyclicDependencies`, `TaskQueueTests` và architecture gate.
