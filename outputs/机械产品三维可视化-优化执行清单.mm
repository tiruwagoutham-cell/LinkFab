<?xml version="1.0" encoding="UTF-8"?>
<map version="1.0.1">
  <node ID="root" TEXT="机械产品三维可视化平台：优化执行清单">
    <node ID="positioning" TEXT="项目定位" POSITION="right">
      <node ID="positioning-goal" TEXT="统一网页入口 + 云端服务 + 本地 Windows Worker + SolidWorks 2025"/>
      <node ID="positioning-loop" TEXT="内部建模发布 → 客户选型预览 → STEP下载 → 自定义生成 → 缓存沉淀"/>
      <node ID="positioning-v1" TEXT="第一个正式版本同时验收零件和装配体"/>
      <node ID="positioning-team" TEXT="团队：1–2人，从零开发"/>
      <node ID="positioning-time" TEXT="周期：约7–9个月，以真实样本技术验证为准"/>
    </node>
    <node ID="confirmed" TEXT="已确认决策" POSITION="right">
      <node ID="confirmed-part" TEXT="零件样本">
        <node ID="confirmed-part-product" TEXT="垫圈"/>
        <node ID="confirmed-part-count" TEXT="20–50个标准型号"/>
        <node ID="confirmed-part-template" TEXT="单一参数化 .SLDPRT 基模"/>
      </node>
      <node ID="confirmed-assembly" TEXT="装配体样本">
        <node ID="confirmed-assembly-first" TEXT="第一个正式版本必须支持"/>
        <node ID="confirmed-assembly-package" TEXT="使用 Pack and Go 完整依赖包"/>
        <node ID="confirmed-assembly-cover" TEXT="覆盖子装配体、重复零件、配置、抑制与轻量化"/>
      </node>
      <node ID="confirmed-system" TEXT="一套系统">
        <node ID="confirmed-admin" TEXT="/admin 内部管理后台"/>
        <node ID="confirmed-public" TEXT="公开产品选型前台"/>
        <node ID="confirmed-shared" TEXT="共用数据库、对象存储和任务服务"/>
      </node>
      <node ID="confirmed-generation" TEXT="生成策略">
        <node ID="confirmed-hot" TEXT="标准规格发布前预生成"/>
        <node ID="confirmed-cold" TEXT="自定义规格异步按需生成"/>
        <node ID="confirmed-cache" TEXT="相同参数指纹直接复用缓存"/>
        <node ID="confirmed-private" TEXT="自定义结果默认仅创建者可见"/>
        <node ID="confirmed-popular" TEXT="热门规格自动推荐，管理员审核后公开"/>
      </node>
      <node ID="confirmed-login" TEXT="邮箱 + 手机 + 微信统一账户"/>
      <node ID="confirmed-deploy" TEXT="中国大陆云服务器 + 对象存储"/>
      <node ID="confirmed-tenant" TEXT="首期单制造商，底层保留 tenantId"/>
      <node ID="confirmed-old" TEXT="model-building2.exe 只参考功能，不迁移旧数据"/>
    </node>
    <node ID="roles" TEXT="用户与权限" POSITION="right">
      <node ID="roles-anon" TEXT="匿名访客">
        <node ID="roles-anon-browse" TEXT="浏览公开产品"/>
        <node ID="roles-anon-preview" TEXT="标准选型、GLB预览、参考测量与剖切"/>
      </node>
      <node ID="roles-customer" TEXT="已验证客户">
        <node ID="roles-customer-download" TEXT="下载STEP"/>
        <node ID="roles-customer-custom" TEXT="提交自定义参数"/>
        <node ID="roles-customer-private" TEXT="查看私有模型和任务"/>
        <node ID="roles-customer-norules" TEXT="不能编辑产品规则"/>
      </node>
      <node ID="roles-engineer" TEXT="产品工程师">
        <node ID="roles-engineer-product" TEXT="维护产品、参数、规则、基模和映射"/>
        <node ID="roles-engineer-test" TEXT="执行测试生成并修复错误"/>
      </node>
      <node ID="roles-publisher" TEXT="发布管理员">
        <node ID="roles-publisher-version" TEXT="审核并发布不可变版本"/>
        <node ID="roles-publisher-popular" TEXT="审核热门规格并分配正式型号"/>
      </node>
      <node ID="roles-system" TEXT="系统管理员">
        <node ID="roles-system-user" TEXT="用户、Worker、日志和密钥"/>
        <node ID="roles-system-backup" TEXT="云资源、备份与恢复"/>
      </node>
    </node>
    <node ID="architecture" TEXT="系统架构" POSITION="right">
      <node ID="architecture-browser" TEXT="浏览器层">
        <node ID="architecture-public" TEXT="公开选型前台"/>
        <node ID="architecture-admin" TEXT="内部管理后台"/>
        <node ID="architecture-no-com" TEXT="禁止直接调用 SolidWorks COM"/>
      </node>
      <node ID="architecture-cloud" TEXT="云端层">
        <node ID="architecture-api" TEXT="HTTPS API"/>
        <node ID="architecture-auth" TEXT="身份、权限和租户"/>
        <node ID="architecture-product" TEXT="产品、规则、版本和发布"/>
        <node ID="architecture-job" TEXT="任务快照、持久化队列和缓存"/>
        <node ID="architecture-db" TEXT="PostgreSQL"/>
        <node ID="architecture-storage" TEXT="私有对象存储 + CDN + 签名下载"/>
      </node>
      <node ID="architecture-worker" TEXT="Windows Worker">
        <node ID="architecture-outbound" TEXT="主动出站获取任务，不暴露本机端口"/>
        <node ID="architecture-supervisor" TEXT="Supervisor 负责超时、重启和健康检查"/>
        <node ID="architecture-sta" TEXT="隔离 STA Job Process"/>
        <node ID="architecture-single" TEXT="每个 SolidWorks 实例一次只执行一个任务"/>
        <node ID="architecture-copy" TEXT="复制不可变模板到任务目录后修改"/>
      </node>
      <node ID="architecture-artifact" TEXT="制品管线">
        <node ID="architecture-step" TEXT="SolidWorks 导出 STEP 或中间格式"/>
        <node ID="architecture-glb" TEXT="独立转换器生成 GLB"/>
        <node ID="architecture-validate" TEXT="验证文件头、大小、网格、包围盒、单位和可加载性"/>
      </node>
    </node>
    <node ID="modeling" TEXT="内部建模与发布流程" POSITION="right">
      <node ID="modeling-create" TEXT="创建产品草稿"/>
      <node ID="modeling-data" TEXT="录入或导入属性和标准型号"/>
      <node ID="modeling-upload" TEXT="上传 .SLDPRT 或装配体 Pack and Go 压缩包"/>
      <node ID="modeling-discover" TEXT="Worker读取文档类型、配置、方程式和组件树"/>
      <node ID="modeling-bind" TEXT="可视化建立网页参数与 SolidWorks 变量映射"/>
      <node ID="modeling-rule" TEXT="公式或积木编辑产品规则"/>
      <node ID="modeling-static" TEXT="类型、单位、依赖、范围和映射静态校验"/>
      <node ID="modeling-test" TEXT="测试写入、重建、回读和导出"/>
      <node ID="modeling-review" TEXT="业务核对参数、关键尺寸、STEP和GLB"/>
      <node ID="modeling-publish" TEXT="发布不可变产品版本"/>
      <node ID="modeling-pregen" TEXT="标准型号批量预生成成功后上线"/>
    </node>
    <node ID="rules" TEXT="规则引擎" POSITION="right">
      <node ID="rules-reference" TEXT="参考旧工具的简洁语法，底层重新实现"/>
      <node ID="rules-editors" TEXT="公式编辑器 + 可视化积木">
        <node ID="rules-ast" TEXT="共用统一规则 AST"/>
        <node ID="rules-roundtrip" TEXT="双向转换后语义与结果一致"/>
        <node ID="rules-publish" TEXT="不可无损转换的规则禁止发布"/>
      </node>
      <node ID="rules-syntax" TEXT="基础语法">
        <node ID="rules-enum" TEXT="枚举：M6;M8;M10"/>
        <node ID="rules-range" TEXT="范围：[10,50]:1"/>
        <node ID="rules-ref" TEXT="属性引用：@内径"/>
        <node ID="rules-dynamic" TEXT="动态范围：{=[10,@外径/2]:1}"/>
        <node ID="rules-name" TEXT="型号模板：{=@标准-@内径-@外径-@厚度}"/>
        <node ID="rules-table" TEXT="二维关系表和显示值转换"/>
      </node>
      <node ID="rules-capabilities" TEXT="V1安全能力">
        <node ID="rules-types" TEXT="数字、整数、布尔、枚举、文本"/>
        <node ID="rules-units" TEXT="长度、角度、计数、无量纲、文本"/>
        <node ID="rules-ops" TEXT="算术、比较、AND、OR、NOT"/>
        <node ID="rules-condition" TEXT="IF、SWITCH、查表"/>
        <node ID="rules-functions" TEXT="ROUND、CEIL、FLOOR、ABS、MIN、MAX"/>
        <node ID="rules-validation" TEXT="缺失引用、单位、除零、越界和循环依赖检测"/>
      </node>
      <node ID="rules-deny" TEXT="明确禁止">
        <node ID="rules-deny-loop" TEXT="while、for、递归"/>
        <node ID="rules-deny-script" TEXT="任意脚本和动态代码"/>
        <node ID="rules-deny-io" TEXT="文件、网络、数据库和系统命令"/>
        <node ID="rules-deny-com" TEXT="规则直接调用 COM API"/>
      </node>
    </node>
    <node ID="part" TEXT="零件 Worker" POSITION="right">
      <node ID="part-copy" TEXT="复制 .SLDPRT 到任务目录"/>
      <node ID="part-open" TEXT="验证文档类型、路径和配置"/>
      <node ID="part-equations" TEXT="读取方程式和全局变量"/>
      <node ID="part-write" TEXT="按显式映射写入规范化数值与单位"/>
      <node ID="part-rebuild" TEXT="重建并检查状态"/>
      <node ID="part-readback" TEXT="回读最终值并比对"/>
      <node ID="part-export" TEXT="导出 STEP 和 GLB 中间格式"/>
      <node ID="part-receipt" TEXT="上传制品和结构化回执"/>
    </node>
    <node ID="assembly" TEXT="装配体 Worker" POSITION="right">
      <node ID="assembly-package" TEXT="只接受完整依赖包">
        <node ID="assembly-packgo" TEXT="根 .SLDASM + 子装配体 + 零件 + 配置"/>
        <node ID="assembly-noorphan" TEXT="缺少引用时阻止执行"/>
      </node>
      <node ID="assembly-identity" TEXT="组件双身份">
        <node ID="assembly-instance" TEXT="实例身份：完整组件路径"/>
        <node ID="assembly-shared" TEXT="共享源身份：源文件 + 引用配置"/>
      </node>
      <node ID="assembly-traverse" TEXT="按当前配置递归遍历组件树"/>
      <node ID="assembly-order" TEXT="不依赖组件返回顺序"/>
      <node ID="assembly-state" TEXT="处理抑制、隐藏、轻量化和缺失引用"/>
      <node ID="assembly-null" TEXT="GetModelDoc2为空不等于组件不存在"/>
      <node ID="assembly-dedupe" TEXT="同源文件同配置的模型级写入去重"/>
      <node ID="assembly-config" TEXT="不同引用配置视为不同模型定义"/>
      <node ID="assembly-retraverse" TEXT="配置变化后释放旧结果、重建并重新遍历"/>
      <node ID="assembly-scope" TEXT="区分装配体级实例操作和零件文件级参数写入"/>
      <node ID="assembly-export" TEXT="导出完整装配体 STEP/GLB 并验证"/>
    </node>
    <node ID="commands" TEXT="Worker 白名单命令" POSITION="right">
      <node ID="commands-seteq" TEXT="SET_EQUATION"/>
      <node ID="commands-setcompeq" TEXT="SET_COMPONENT_EQUATION"/>
      <node ID="commands-config" TEXT="SET_ACTIVE_CONFIGURATION"/>
      <node ID="commands-prop" TEXT="SET_CUSTOM_PROPERTY"/>
      <node ID="commands-compprop" TEXT="SET_COMPONENT_CUSTOM_PROPERTY"/>
      <node ID="commands-rebuild" TEXT="REBUILD"/>
      <node ID="commands-save" TEXT="SAVE_AS"/>
      <node ID="commands-preview" TEXT="EXPORT_PREVIEW"/>
      <node ID="commands-step" TEXT="EXPORT_STEP"/>
      <node ID="commands-deny" TEXT="禁止COM方法名、ProgID、任意路径和可执行代码"/>
    </node>
    <node ID="selection" TEXT="客户选型与缓存" POSITION="left">
      <node ID="selection-standard" TEXT="标准规格">
        <node ID="selection-standard-direct" TEXT="直接加载预生成 GLB"/>
        <node ID="selection-standard-login" TEXT="登录后通过短时URL下载 STEP"/>
      </node>
      <node ID="selection-custom" TEXT="自定义规格">
        <node ID="selection-custom-validate" TEXT="规则计算和参数校验"/>
        <node ID="selection-custom-fingerprint" TEXT="产品、基模、规则、映射、参数和版本生成指纹"/>
        <node ID="selection-custom-hit" TEXT="命中缓存直接复用"/>
        <node ID="selection-custom-miss" TEXT="未命中则创建不可变任务快照"/>
        <node ID="selection-custom-private" TEXT="结果默认仅创建者可见"/>
      </node>
      <node ID="selection-popular" TEXT="热门规格沉淀">
        <node ID="selection-metrics" TEXT="选型、命中、预览、下载和企业数"/>
        <node ID="selection-candidate" TEXT="达到阈值进入候选池"/>
        <node ID="selection-review" TEXT="管理员核对模型并分配正式型号"/>
        <node ID="selection-public" TEXT="审核后发布为公开标准规格"/>
      </node>
    </node>
    <node ID="viewer" TEXT="网页三维查看器" POSITION="left">
      <node ID="viewer-load" TEXT="GLB加载、旋转、缩放、平移和复位"/>
      <node ID="viewer-material" TEXT="统一轻量材质"/>
      <node ID="viewer-camera" TEXT="正交与透视视图"/>
      <node ID="viewer-measure" TEXT="两点距离参考测量"/>
      <node ID="viewer-values" TEXT="显示规则结果和SolidWorks回读准确值"/>
      <node ID="viewer-section" TEXT="单个可移动剖切平面"/>
      <node ID="viewer-axis" TEXT="X/Y/Z快速剖切、翻转和复位"/>
      <node ID="viewer-warning" TEXT="GLB测量仅供参考，不作为CAD工程精度"/>
    </node>
    <node ID="security" TEXT="登录、安全与部署" POSITION="left">
      <node ID="security-identities" TEXT="统一用户绑定邮箱、手机和微信身份"/>
      <node ID="security-access" TEXT="匿名预览，登录后下载和生成"/>
      <node ID="security-mainland" TEXT="中国大陆云服务器、数据库、队列和对象存储"/>
      <node ID="security-https" TEXT="HTTPS和管理后台角色权限"/>
      <node ID="security-private" TEXT="基模、装配体依赖包、STEP和回执私有存储"/>
      <node ID="security-glb" TEXT="GLB和图片通过CDN分发"/>
      <node ID="security-signed" TEXT="STEP短时签名URL"/>
      <node ID="security-upload" TEXT="上传校验扩展名、魔数、大小、压缩层级和路径穿越"/>
      <node ID="security-secrets" TEXT="密钥和Token通过环境变量或密钥服务注入"/>
      <node ID="security-signing" TEXT="正式Worker和安装包进行代码签名"/>
      <node ID="security-no-false" TEXT="不承诺GLB降精度、STEP头信息能绝对防复制"/>
    </node>
    <node ID="metrics" TEXT="效果监控与数据分析" POSITION="left">
      <node ID="metrics-web" TEXT="PV、UV、产品访问、选型漏斗和下载转化"/>
      <node ID="metrics-rules" TEXT="规则失败率、错误类型和求值耗时"/>
      <node ID="metrics-cache" TEXT="缓存命中率、冷生成率和热门候选"/>
      <node ID="metrics-worker" TEXT="Worker在线状态、成功率、P50/P95耗时"/>
      <node ID="metrics-sw" TEXT="许可、启动、重建和回读错误"/>
      <node ID="metrics-convert" TEXT="STEP/GLB成功率、大小和加载失败"/>
      <node ID="metrics-queue" TEXT="队列长度、等待、重试和死信"/>
      <node ID="metrics-business" TEXT="活跃企业、标准/自定义比例和热门转正率"/>
    </node>
    <node ID="scope" TEXT="版本范围" POSITION="left">
      <node ID="scope-p0" TEXT="P0：第一个正式版本">
        <node ID="scope-p0-data" TEXT="产品、参数、规则、基模、映射和版本模型"/>
        <node ID="scope-p0-editors" TEXT="公式与积木双编辑器"/>
        <node ID="scope-p0-cad" TEXT="零件与装配体解析、生成和验收"/>
        <node ID="scope-p0-generation" TEXT="标准预生成 + 自定义异步生成 + 缓存"/>
        <node ID="scope-p0-web" TEXT="公开选型、GLB预览、参考测量、剖切和STEP下载"/>
        <node ID="scope-p0-auth" TEXT="邮箱、手机和微信统一登录"/>
        <node ID="scope-p0-cloud" TEXT="大陆云部署、监控、备份和恢复"/>
      </node>
      <node ID="scope-p1" TEXT="P1：V1后增强">
        <node ID="scope-p1-products" TEXT="更多产品族和批量目录"/>
        <node ID="scope-p1-debug" TEXT="更丰富积木节点和规则调试器"/>
        <node ID="scope-p1-diff" TEXT="版本差异比较"/>
        <node ID="scope-p1-workers" TEXT="多Worker调度和许可容量"/>
        <node ID="scope-p1-package" TEXT="产品包导入导出"/>
        <node ID="scope-p1-plugin" TEXT="SolidWorks插件：搜索、选型、插入预生成模型"/>
      </node>
      <node ID="scope-later" TEXT="暂缓">
        <node ID="scope-later-customer" TEXT="客户编辑产品规则"/>
        <node ID="scope-later-code" TEXT="任意脚本、循环和递归"/>
        <node ID="scope-later-cad" TEXT="在线任意CAD建模命令"/>
        <node ID="scope-later-replace" TEXT="插件实时替换并保持全部装配配合"/>
        <node ID="scope-later-multi" TEXT="多人同时编辑和自动冲突合并"/>
        <node ID="scope-later-saas" TEXT="多租户开通、计费和品牌门户"/>
        <node ID="scope-later-region" TEXT="多区域双活"/>
        <node ID="scope-later-ocr" TEXT="OCR作为必经数据来源"/>
        <node ID="scope-later-ai" TEXT="AI自动生成可发布规则"/>
        <node ID="scope-later-price" TEXT="在线价格和正式报价"/>
        <node ID="scope-later-measure" TEXT="CAD级网页测量"/>
        <node ID="scope-later-migration" TEXT="旧工具数据迁移"/>
      </node>
    </node>
    <node ID="schedule" TEXT="执行计划" POSITION="left">
      <node ID="schedule-p0" TEXT="P0 技术验证：2–3周">
        <node ID="schedule-p0-work" TEXT="冻结零件/装配体样本，验证SW、组件树和STEP/GLB"/>
      </node>
      <node ID="schedule-p1" TEXT="P1 数据与平台骨架：4周"/>
      <node ID="schedule-p2" TEXT="P2 规则引擎：5–6周"/>
      <node ID="schedule-p3" TEXT="P3 零件Worker：5–6周"/>
      <node ID="schedule-p4" TEXT="P4 装配体Worker：6–8周"/>
      <node ID="schedule-p5" TEXT="P5 网站与缓存：4–5周"/>
      <node ID="schedule-p6" TEXT="P6 身份与生产部署：3–4周"/>
      <node ID="schedule-p7" TEXT="P7 联调与试运营：3周"/>
      <node ID="schedule-total" TEXT="合计约32–38周"/>
    </node>
    <node ID="acceptance" TEXT="验收样本与标准" POSITION="left">
      <node ID="acceptance-part" TEXT="零件样本">
        <node ID="acceptance-part-file" TEXT="真实垫圈 .SLDPRT"/>
        <node ID="acceptance-part-models" TEXT="20–50个标准型号"/>
        <node ID="acceptance-part-cases" TEXT="正常值、边界值和非法值"/>
        <node ID="acceptance-part-outputs" TEXT="全部型号STEP/GLB及错误报告"/>
      </node>
      <node ID="acceptance-assembly" TEXT="装配体样本">
        <node ID="acceptance-assembly-root" TEXT="根装配体 + 子装配体 + 多个零件"/>
        <node ID="acceptance-assembly-repeat" TEXT="重复实例和至少两个引用配置"/>
        <node ID="acceptance-assembly-state" TEXT="至少一个抑制或轻量化组件"/>
        <node ID="acceptance-assembly-eq" TEXT="根方程式和至少一个组件内部方程式"/>
        <node ID="acceptance-assembly-cases" TEXT="10个以上参考参数组合"/>
      </node>
      <node ID="acceptance-rules" TEXT="规则">
        <node ID="acceptance-rules-test" TEXT="支持语法和非法输入都有测试"/>
        <node ID="acceptance-rules-roundtrip" TEXT="公式/积木双向转换一致"/>
        <node ID="acceptance-rules-cycle" TEXT="循环依赖禁止发布"/>
      </node>
      <node ID="acceptance-performance" TEXT="初始性能目标">
        <node ID="acceptance-cache" TEXT="缓存命中API P95不高于2秒"/>
        <node ID="acceptance-glb" TEXT="小于10MB GLB约定网络下3秒内可交互"/>
        <node ID="acceptance-part-time" TEXT="零件冷生成P95不高于120秒"/>
        <node ID="acceptance-assembly-time" TEXT="装配体冷生成P95不高于300秒"/>
        <node ID="acceptance-baseline" TEXT="正式SLA在技术验证后冻结"/>
      </node>
    </node>
    <node ID="inputs" TEXT="开工前必须提供" POSITION="left">
      <node ID="inputs-part" TEXT="垫圈基模、参数表、方程式清单和关键尺寸验收表"/>
      <node ID="inputs-assembly" TEXT="真实Pack and Go包、配置说明、参数映射和参考组合"/>
      <node ID="inputs-sw" TEXT="SolidWorks 2025具体Service Pack和许可情况"/>
      <node ID="inputs-output" TEXT="期望STEP和GLB质量样例"/>
      <node ID="inputs-cloud" TEXT="域名、ICP备案、云资源和对象存储"/>
      <node ID="inputs-auth" TEXT="邮件、短信、微信开放平台和回调配置"/>
    </node>
    <node ID="risks" TEXT="主要风险" POSITION="left">
      <node ID="risks-assembly" TEXT="装配体引用、配置和抑制状态复杂"/>
      <node ID="risks-com" TEXT="SolidWorks COM卡死、弹窗和许可"/>
      <node ID="risks-readback" TEXT="写入成功但重建或回读错误"/>
      <node ID="risks-glb" TEXT="GLB转换质量和速度"/>
      <node ID="risks-rules" TEXT="公式与积木双向转换失真"/>
      <node ID="risks-scope" TEXT="范围继续膨胀"/>
      <node ID="risks-capacity" TEXT="单Worker容量和SolidWorks许可成本"/>
      <node ID="risks-auth" TEXT="三种登录账户重复与外部审核"/>
      <node ID="risks-icp" TEXT="中国大陆域名和ICP备案前置条件"/>
    </node>
  </node>
</map>
