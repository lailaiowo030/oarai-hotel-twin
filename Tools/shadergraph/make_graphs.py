#!/usr/bin/env python3
"""
Generates the project's six Shader Graphs (Shader Graph 17.3 / Unity 6.3 format).

Each graph is a URP target whose surface is computed by one Custom Function node (File mode) that calls
Assets/_Project/Art/Shaders/HLSL/OaraiSurfaces.hlsl. Material properties are real Shader Graph properties
(editable in the material inspector), so the graphs can be opened and extended in the Shader Graph editor.

    python3 Tools/shadergraph/make_graphs.py            # writes into Assets/_Project/Art/Shaders/Graphs
"""
import json
import os
import uuid

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Shaders', 'Graphs')
HLSL_DIR = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Shaders', 'HLSL')
NS = uuid.UUID('6c1e2a7e-0a1b-4f3c-9d55-0a7a1b0e2f11')

# Fixed GUIDs so materials and the Custom Function nodes keep their references.
HLSL_GUIDS = {
    'OaraiCommon.hlsl': '4f1b0c2a9e7d4a58b3c6d1e2f3a4b5c6',
    'OaraiSurfaces.hlsl': '7a2c4e6f8b0d4c1e9f3a5b7c9d1e3f50',
}


def oid(*parts):
    return uuid.uuid5(NS, '/'.join(str(p) for p in parts)).hex


def guid_str(*parts):
    return str(uuid.uuid5(NS, 'guid/' + '/'.join(str(p) for p in parts)))


def ref(i):
    return {'m_Id': i}


def draw(x, y, w=200.0, h=120.0):
    return {'m_Expanded': True, 'm_Position': {'serializedVersion': '2', 'x': float(x), 'y': float(y), 'width': float(w), 'height': float(h)}}


def v3(x=0.0, y=0.0, z=0.0):
    return {'x': float(x), 'y': float(y), 'z': float(z)}


def v4(x=0.0, y=0.0, z=0.0, w=0.0):
    return {'x': float(x), 'y': float(y), 'z': float(z), 'w': float(w)}


class Graph:
    def __init__(self, name):
        self.name = name
        self.objects = []
        self.nodes = []
        self.edges = []
        self.properties = []
        self.vertex_blocks = []
        self.fragment_blocks = []
        self.n = 0

    def new_id(self, *parts):
        self.n += 1
        return oid(self.name, self.n, *parts)

    # ---- slots ------------------------------------------------------------------------------------------------
    def slot(self, kind, slot_id, display, output_name, slot_type, stage=3, value=None, extra=None):
        sid = self.new_id('slot', display)
        base = {'m_SGVersion': 0, 'm_ObjectId': sid, 'm_Id': slot_id, 'm_DisplayName': display, 'm_SlotType': slot_type,
                'm_Hidden': False, 'm_ShaderOutputName': output_name, 'm_StageCapability': stage}
        if kind == 'v1':
            base.update({'m_Type': 'UnityEditor.ShaderGraph.Vector1MaterialSlot', 'm_Value': float(value or 0.0),
                         'm_DefaultValue': float(value or 0.0), 'm_Labels': []})
        elif kind == 'v3':
            val = value or v3()
            base.update({'m_Type': 'UnityEditor.ShaderGraph.Vector3MaterialSlot', 'm_Value': val, 'm_DefaultValue': v3(), 'm_Labels': []})
        elif kind == 'v4':
            val = value or v4()
            base.update({'m_Type': 'UnityEditor.ShaderGraph.Vector4MaterialSlot', 'm_Value': val, 'm_DefaultValue': v4(), 'm_Labels': []})
        elif kind == 'tex_in':
            base.update({'m_Type': 'UnityEditor.ShaderGraph.Texture2DInputMaterialSlot', 'm_BareResource': False,
                         'm_Texture': {'m_SerializedTexture': '{"texture":{"instanceID":0}}', 'm_Guid': ''}, 'm_DefaultType': 0})
        elif kind == 'tex_out':
            base.update({'m_Type': 'UnityEditor.ShaderGraph.Texture2DMaterialSlot', 'm_BareResource': False})
        elif kind == 'screen':
            base.update({'m_Type': 'UnityEditor.ShaderGraph.ScreenPositionMaterialSlot', 'm_Value': v4(), 'm_DefaultValue': v4(),
                         'm_Labels': [], 'm_ScreenSpaceType': 0})
        else:
            raise ValueError(kind)
        if extra:
            base.update(extra)
        self.objects.append(base)
        return sid

    def add_node(self, obj):
        self.objects.append(obj)
        self.nodes.append(obj['m_ObjectId'])
        return obj['m_ObjectId']

    def node_base(self, type_name, name, slots, x, y, sg=0, extra=None):
        nid = self.new_id('node', name)
        o = {'m_SGVersion': sg, 'm_Type': type_name, 'm_ObjectId': nid, 'm_Group': ref(''), 'm_Name': name,
             'm_DrawState': draw(x, y), 'm_Slots': [ref(s) for s in slots], 'synonyms': [], 'm_Precision': 0,
             'm_PreviewExpanded': False, 'm_DismissedVersion': 0, 'm_PreviewMode': 0,
             'm_CustomColors': {'m_SerializableColors': []}}
        if extra:
            o.update(extra)
        return self.add_node(o), o

    def edge(self, out_node, out_slot, in_node, in_slot):
        self.edges.append({'m_OutputSlot': {'m_Node': ref(out_node), 'm_SlotId': out_slot},
                           'm_InputSlot': {'m_Node': ref(in_node), 'm_SlotId': in_slot}})

    # ---- properties -------------------------------------------------------------------------------------------
    def prop(self, kind, display, reference, default=None, hidden=False, hdr=False, rng=None, normal=False):
        pid = self.new_id('prop', reference)
        default_ref = '_' + display.replace(' ', '_')
        common = {'m_ObjectId': pid, 'm_Guid': {'m_GuidSerialized': guid_str(self.name, reference)}, 'm_Name': display,
                  'm_DefaultRefNameVersion': 1, 'm_RefNameGeneratedByDisplayName': display, 'm_DefaultReferenceName': default_ref,
                  'm_OverrideReferenceName': reference if reference != default_ref else '', 'm_GeneratePropertyBlock': True,
                  'm_UseCustomSlotLabel': False, 'm_CustomSlotLabel': '', 'm_DismissedVersion': 0, 'm_Precision': 0,
                  'overrideHLSLDeclaration': False, 'hlslDeclarationOverride': 0, 'm_Hidden': hidden}
        if kind == 'color':
            c = default or (1, 1, 1, 1)
            o = {'m_SGVersion': 3, 'm_Type': 'UnityEditor.ShaderGraph.Internal.ColorShaderProperty', **common,
                 'm_Value': {'r': float(c[0]), 'g': float(c[1]), 'b': float(c[2]), 'a': float(c[3])}, 'isMainColor': reference == '_BaseColor',
                 'm_ColorMode': 1 if hdr else 0}
        elif kind == 'float':
            o = {'m_SGVersion': 1, 'm_Type': 'UnityEditor.ShaderGraph.Internal.Vector1ShaderProperty', **common,
                 'm_Value': float(default or 0.0), 'm_FloatType': 1 if rng else 0,
                 'm_RangeValues': {'x': float(rng[0]), 'y': float(rng[1])} if rng else {'x': 0.0, 'y': 1.0}}
        elif kind == 'tex':
            o = {'m_SGVersion': 0, 'm_Type': 'UnityEditor.ShaderGraph.Internal.Texture2DShaderProperty', **common,
                 'm_Value': {'m_SerializedTexture': '{"texture":{"instanceID":0}}', 'm_Guid': ''},
                 'isMainTexture': reference == '_BaseMap', 'useTilingAndOffset': False, 'm_Modifiable': True,
                 'm_DefaultType': 3 if normal else (2 if default == 'grey' else 0)}
        else:
            raise ValueError(kind)
        self.objects.append(o)
        self.properties.append(pid)
        return pid, kind

    def property_node(self, prop, x, y):
        pid, kind = prop
        slot_kind = {'color': 'v4', 'float': 'v1', 'tex': 'tex_out'}[kind]
        display = next(o['m_Name'] for o in self.objects if o['m_ObjectId'] == pid)
        s = self.slot(slot_kind, 0, display, 'Out', 1, stage=3)
        nid, _ = self.node_base('UnityEditor.ShaderGraph.PropertyNode', 'Property', [s], x, y, extra={'m_Property': ref(pid)})
        return nid

    # ---- geometry inputs -------------------------------------------------------------------------------------
    def position_node(self, space, x, y):
        s = self.slot('v3', 0, 'Out', 'Out', 1)
        nid, _ = self.node_base('UnityEditor.ShaderGraph.PositionNode', 'Position', [s], x, y, sg=1,
                                extra={'m_PreviewMode': 2, 'm_Space': space, 'm_PositionSource': 0})
        return nid

    def normal_node(self, space, x, y):
        s = self.slot('v3', 0, 'Out', 'Out', 1)
        nid, _ = self.node_base('UnityEditor.ShaderGraph.NormalVectorNode', 'Normal Vector', [s], x, y, extra={'m_PreviewMode': 2, 'm_Space': space})
        return nid

    def uv_node(self, x, y):
        s = self.slot('v4', 0, 'Out', 'Out', 1)
        nid, _ = self.node_base('UnityEditor.ShaderGraph.UVNode', 'UV', [s], x, y, extra={'m_OutputChannel': 0})
        return nid

    def vertex_color_node(self, x, y):
        s = self.slot('v4', 0, 'Out', 'Out', 1)
        nid, _ = self.node_base('UnityEditor.ShaderGraph.VertexColorNode', 'Vertex Color', [s], x, y, extra={'m_PreviewMode': 2})
        return nid

    def screen_position_node(self, x, y):
        s = self.slot('v4', 0, 'Out', 'Out', 1, stage=2)
        nid, _ = self.node_base('UnityEditor.ShaderGraph.ScreenPositionNode', 'Screen Position', [s], x, y, extra={'m_ScreenSpaceType': 0})
        return nid

    def scene_depth_node(self, x, y):
        s_in = self.slot('screen', 0, 'UV', 'UV', 0, stage=2)
        s_out = self.slot('v1', 1, 'Out', 'Out', 1, stage=2)
        nid, _ = self.node_base('UnityEditor.ShaderGraph.SceneDepthNode', 'Scene Depth', [s_in, s_out], x, y, extra={'m_DepthSamplingMode': 2})
        return nid

    # ---- custom function -------------------------------------------------------------------------------------
    def custom_function(self, function, inputs, outputs, x, y, stage=3):
        """inputs/outputs: list of (name, kind) with kind in v1, v3, v4, tex. Returns (node id, {name: slot id})."""
        slots, ids, k = [], {}, 0
        for name, kind in inputs:
            sk = 'tex_in' if kind == 'tex' else kind
            slots.append(self.slot(sk, k, name, name, 0, stage=stage))
            ids[name] = k
            k += 1
        for name, kind in outputs:
            slots.append(self.slot(kind, k, name, name, 1, stage=stage))
            ids[name] = k
            k += 1
        nid, _ = self.node_base('UnityEditor.ShaderGraph.CustomFunctionNode', function + ' (Custom Function)', slots, x, y, sg=1,
                                extra={'synonyms': ['code', 'HLSL'], 'm_SourceType': 0, 'm_FunctionName': function,
                                       'm_FunctionSource': HLSL_GUIDS['OaraiSurfaces.hlsl'], 'm_FunctionSourceUsePragmas': True,
                                       'm_FunctionBody': ''})
        return nid, ids

    # ---- master stack -----------------------------------------------------------------------------------------
    BLOCKS = {
        'VertexDescription.Position': ('pos', 'Position', 'Position', 1),
        'VertexDescription.Normal': ('nrm_obj', 'Normal', 'Normal', 1),
        'VertexDescription.Tangent': ('tan', 'Tangent', 'Tangent', 1),
        'SurfaceDescription.BaseColor': ('rgb', 'Base Color', 'BaseColor', 2),
        'SurfaceDescription.NormalWS': ('nrm_ws', 'Normal (World Space)', 'NormalWS', 2),
        'SurfaceDescription.Metallic': ('f0', 'Metallic', 'Metallic', 2),
        'SurfaceDescription.Smoothness': ('f05', 'Smoothness', 'Smoothness', 2),
        'SurfaceDescription.Emission': ('hdr', 'Emission', 'Emission', 2),
        'SurfaceDescription.Occlusion': ('f1', 'Ambient Occlusion', 'Occlusion', 2),
        'SurfaceDescription.Alpha': ('f1', 'Alpha', 'Alpha', 2),
        'SurfaceDescription.AlphaClipThreshold': ('f05', 'Alpha Clip Threshold', 'AlphaClipThreshold', 2),
    }

    def block(self, descriptor, x, y):
        kind, display, output, stage = self.BLOCKS[descriptor]
        sid = self.new_id('blockslot', descriptor)
        base = {'m_SGVersion': 0, 'm_ObjectId': sid, 'm_Id': 0, 'm_DisplayName': display, 'm_SlotType': 0, 'm_Hidden': False,
                'm_ShaderOutputName': output, 'm_StageCapability': stage}
        if kind in ('pos', 'nrm_obj', 'tan', 'nrm_ws'):
            t = {'pos': 'PositionMaterialSlot', 'nrm_obj': 'NormalMaterialSlot', 'tan': 'TangentMaterialSlot', 'nrm_ws': 'NormalMaterialSlot'}[kind]
            base.update({'m_Type': 'UnityEditor.ShaderGraph.' + t, 'm_Value': v3(), 'm_DefaultValue': v3(), 'm_Labels': [],
                         'm_Space': 2 if kind == 'nrm_ws' else 0})
        elif kind in ('rgb', 'hdr'):
            base.update({'m_Type': 'UnityEditor.ShaderGraph.ColorRGBMaterialSlot',
                         'm_Value': v3(0.5, 0.5, 0.5) if kind == 'rgb' else v3(), 'm_DefaultValue': v3(), 'm_Labels': [],
                         'm_ColorMode': 0 if kind == 'rgb' else 1,
                         'm_DefaultColor': {'r': 0.5, 'g': 0.5, 'b': 0.5, 'a': 1.0} if kind == 'rgb' else {'r': 0.0, 'g': 0.0, 'b': 0.0, 'a': 1.0}})
        else:
            val = {'f0': 0.0, 'f05': 0.5, 'f1': 1.0}[kind]
            base.update({'m_Type': 'UnityEditor.ShaderGraph.Vector1MaterialSlot', 'm_Value': val, 'm_DefaultValue': val, 'm_Labels': []})
        self.objects.append(base)
        bid = self.new_id('block', descriptor)
        o = {'m_SGVersion': 0, 'm_Type': 'UnityEditor.ShaderGraph.BlockNode', 'm_ObjectId': bid, 'm_Group': ref(''), 'm_Name': descriptor,
             'm_DrawState': draw(x, y, 200, 41), 'm_Slots': [ref(sid)], 'synonyms': [], 'm_Precision': 0, 'm_PreviewExpanded': True,
             'm_DismissedVersion': 0, 'm_PreviewMode': 0, 'm_CustomColors': {'m_SerializableColors': []}, 'm_SerializedDescriptor': descriptor}
        self.objects.append(o)
        self.nodes.append(bid)
        (self.vertex_blocks if descriptor.startswith('Vertex') else self.fragment_blocks).append(bid)
        return bid

    # ---- output -----------------------------------------------------------------------------------------------
    def write(self, path, target):
        """target: dict(lit, surface(0 opaque,1 transparent), alpha_clip, render_face, cast_shadows, zwrite, custom_gui)."""
        tid, sid = self.new_id('target'), self.new_id('subtarget')
        target_obj = {'m_SGVersion': 1, 'm_Type': 'UnityEditor.Rendering.Universal.ShaderGraph.UniversalTarget', 'm_ObjectId': tid,
                      'm_Datas': [], 'm_ActiveSubTarget': ref(sid), 'm_AllowMaterialOverride': False,
                      'm_SurfaceType': target.get('surface', 0), 'm_ZTestMode': 4, 'm_ZWriteControl': target.get('zwrite', 0),
                      'm_AlphaMode': 0, 'm_RenderFace': target.get('render_face', 2), 'm_AlphaClip': target.get('alpha_clip', False),
                      'm_CastShadows': target.get('cast_shadows', True), 'm_ReceiveShadows': target.get('receive_shadows', True),
                      'm_DisableTint': False, 'm_AdditionalMotionVectorMode': 0, 'm_AlembicMotionVectors': False,
                      'm_SupportsLODCrossFade': target.get('lod_crossfade', False), 'm_CustomEditorGUI': '', 'm_SupportVFX': False}
        if target.get('lit', True):
            sub = {'m_SGVersion': 2, 'm_Type': 'UnityEditor.Rendering.Universal.ShaderGraph.UniversalLitSubTarget', 'm_ObjectId': sid,
                   'm_WorkflowMode': 1, 'm_NormalDropOffSpace': 2, 'm_ClearCoat': False, 'm_BlendModePreserveSpecular': True}
        else:
            sub = {'m_SGVersion': 2, 'm_Type': 'UnityEditor.Rendering.Universal.ShaderGraph.UniversalUnlitSubTarget', 'm_ObjectId': sid}
        cat_id = self.new_id('category')
        category = {'m_SGVersion': 0, 'm_Type': 'UnityEditor.ShaderGraph.CategoryData', 'm_ObjectId': cat_id, 'm_Name': '',
                    'm_ChildObjectList': [ref(p) for p in self.properties]}
        graph = {'m_SGVersion': 3, 'm_Type': 'UnityEditor.ShaderGraph.GraphData', 'm_ObjectId': self.new_id('graph'),
                 'm_Properties': [ref(p) for p in self.properties], 'm_Keywords': [], 'm_Dropdowns': [], 'm_CategoryData': [ref(cat_id)],
                 'm_Nodes': [ref(n) for n in self.nodes], 'm_GroupDatas': [], 'm_StickyNoteDatas': [], 'm_Edges': self.edges,
                 'm_VertexContext': {'m_Position': {'x': 600.0, 'y': -300.0}, 'm_Blocks': [ref(b) for b in self.vertex_blocks]},
                 'm_FragmentContext': {'m_Position': {'x': 600.0, 'y': 0.0}, 'm_Blocks': [ref(b) for b in self.fragment_blocks]},
                 'm_PreviewData': {'serializedMesh': {'m_SerializedMesh': '{"mesh":{"instanceID":0}}', 'm_Guid': ''}, 'preventRotation': False},
                 'm_Path': 'Oarai', 'm_GraphPrecision': 1, 'm_PreviewMode': 2, 'm_OutputNode': ref(''), 'm_SubDatas': [],
                 'm_ActiveTargets': [ref(tid)]}
        parts = [graph, category] + self.objects + [target_obj, sub]
        text = '\n\n'.join(json.dumps(p, indent=4, ensure_ascii=False) for p in parts) + '\n'
        with open(path, 'w', encoding='utf-8', newline='\n') as f:
            f.write(text)
        meta = path + '.meta'
        with open(meta, 'w', encoding='utf-8', newline='\n') as f:
            f.write('fileFormatVersion: 2\nguid: %s\nScriptedImporter:\n  internalIDToNameTable: []\n  externalObjects: {}\n'
                    '  serializedVersion: 2\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
                    '  script: {fileID: 11500000, guid: 625f186215c104763be7675aa2d941aa, type: 3}\n' % oid('meta', self.name))


SURFACE_OUTPUTS = [('Albedo', 'v3'), ('NormalOut', 'v3'), ('MetallicOut', 'v1'), ('SmoothnessOut', 'v1'), ('Occlusion', 'v1'), ('Emission', 'v3')]


def lit_blocks(g, alpha=False, clip=False, vertex_out=None):
    """Adds the vertex and fragment blocks; returns {descriptor: block id}."""
    b = {}
    y = -320
    for d in ('VertexDescription.Position', 'VertexDescription.Normal', 'VertexDescription.Tangent'):
        b[d] = g.block(d, 700, y)
        y += 50
    y = 0
    frag = ['SurfaceDescription.BaseColor', 'SurfaceDescription.NormalWS', 'SurfaceDescription.Metallic',
            'SurfaceDescription.Smoothness', 'SurfaceDescription.Emission', 'SurfaceDescription.Occlusion']
    if alpha or clip:
        frag.append('SurfaceDescription.Alpha')
    if clip:
        frag.append('SurfaceDescription.AlphaClipThreshold')
    for d in frag:
        b[d] = g.block(d, 700, y)
        y += 50
    return b


def wire_props(g, props, x0=-900, y0=-200):
    nodes = {}
    y = y0
    for name, p in props:
        nodes[name] = g.property_node(p, x0, y)
        y += 60
    return nodes


def surface_props(g, base=(0.8, 0.78, 0.74, 1), tiling=0.8, smooth=0.35, metal=0.0, normal=0.8, variation=0.5, exposure=0.0, porosity=0.5):
    return [
        ('BaseColor', g.prop('color', 'Base Color', '_BaseColor', base)),
        ('BaseMap', g.prop('tex', 'Detail Map', '_BaseMap', 'grey')),
        ('NormalMap', g.prop('tex', 'Normal Map', '_NormalMap', normal=True)),
        ('Tiling', g.prop('float', 'Tiling Per Metre', '_Tiling', tiling)),
        ('NormalStrength', g.prop('float', 'Normal Strength', '_NormalStrength', normal, rng=(0, 2))),
        ('Smoothness', g.prop('float', 'Smoothness', '_Smoothness', smooth, rng=(0, 1))),
        ('Metallic', g.prop('float', 'Metallic', '_Metallic', metal, rng=(0, 1))),
        ('Variation', g.prop('float', 'Colour Variation', '_Variation', variation, rng=(0, 1))),
        ('WeatherExposure', g.prop('float', 'Weather Exposure', '_WeatherExposure', exposure, rng=(0, 1))),
        ('Porosity', g.prop('float', 'Porosity', '_Porosity', porosity, rng=(0, 1))),
    ]


def make_stylized_surface():
    g = Graph('StylizedSurface')
    props = surface_props(g)
    props += [('EmissionColor', g.prop('color', 'Emission Color', '_EmissionColor', (0, 0, 0, 1), hdr=True)),
              ('Highlight', g.prop('float', 'Highlight', '_HighlightStrength', 0.0, hidden=False, rng=(0, 1))),
              ('UseUV', g.prop('float', 'Pattern On Mesh UV', '_UseUV', 0.0, rng=(0, 1))),
              ('UseVertexColor', g.prop('float', 'Use Vertex Colour', '_UseVertexColor', 0.0, rng=(0, 1)))]
    pn = wire_props(g, props)
    pos, nrm, uv = g.position_node(2, -900, -400), g.normal_node(2, -900, -320), g.uv_node(-900, -260)
    vcol = g.vertex_color_node(-900, -200)
    inputs = [('PositionWS', 'v3'), ('NormalWS', 'v3'), ('UV', 'v4'), ('UseUV', 'v1'), ('VertexColor', 'v4'), ('UseVertexColor', 'v1'), ('BaseMap', 'tex'), ('NormalMap', 'tex'), ('BaseColor', 'v4'), ('Tiling', 'v1'),
              ('NormalStrength', 'v1'), ('Smoothness', 'v1'), ('Metallic', 'v1'), ('Variation', 'v1'), ('WeatherExposure', 'v1'),
              ('Porosity', 'v1'), ('EmissionColor', 'v4'), ('Highlight', 'v1')]
    cf, ids = g.custom_function('OaraiStylizedSurface', inputs, SURFACE_OUTPUTS, 0, 0, stage=2)
    g.edge(pos, 0, cf, ids['PositionWS']); g.edge(nrm, 0, cf, ids['NormalWS']); g.edge(uv, 0, cf, ids['UV']); g.edge(vcol, 0, cf, ids['VertexColor'])
    for name, _ in props:
        g.edge(pn[name], 0, cf, ids[name])
    b = lit_blocks(g)
    connect_surface(g, cf, ids, b)
    return g, {'lit': True}


def connect_surface(g, cf, ids, b):
    g.edge(cf, ids['Albedo'], b['SurfaceDescription.BaseColor'], 0)
    g.edge(cf, ids['NormalOut'], b['SurfaceDescription.NormalWS'], 0)
    g.edge(cf, ids['MetallicOut'], b['SurfaceDescription.Metallic'], 0)
    g.edge(cf, ids['SmoothnessOut'], b['SurfaceDescription.Smoothness'], 0)
    g.edge(cf, ids['Occlusion'], b['SurfaceDescription.Occlusion'], 0)
    g.edge(cf, ids['Emission'], b['SurfaceDescription.Emission'], 0)


def make_wet_surface():
    g = Graph('WetSurface')
    props = surface_props(g, base=(0.62, 0.6, 0.56, 1), tiling=0.6, smooth=0.25, exposure=1.0, porosity=0.7)
    props += [('PuddleAmount', g.prop('float', 'Puddle Amount', '_PuddleAmount', 0.5, rng=(0, 1))),
              ('PuddleScale', g.prop('float', 'Puddle Scale', '_PuddleScale', 0.35))]
    pn = wire_props(g, props)
    pos, nrm = g.position_node(2, -900, -400), g.normal_node(2, -900, -320)
    inputs = [('PositionWS', 'v3'), ('NormalWS', 'v3'), ('BaseMap', 'tex'), ('NormalMap', 'tex'), ('BaseColor', 'v4'), ('Tiling', 'v1'),
              ('NormalStrength', 'v1'), ('Smoothness', 'v1'), ('Metallic', 'v1'), ('Variation', 'v1'), ('WeatherExposure', 'v1'),
              ('Porosity', 'v1'), ('PuddleAmount', 'v1'), ('PuddleScale', 'v1')]
    cf, ids = g.custom_function('OaraiWetSurface', inputs, SURFACE_OUTPUTS, 0, 0, stage=2)
    g.edge(pos, 0, cf, ids['PositionWS']); g.edge(nrm, 0, cf, ids['NormalWS'])
    for name, _ in props:
        g.edge(pn[name], 0, cf, ids[name])
    b = lit_blocks(g)
    connect_surface(g, cf, ids, b)
    return g, {'lit': True}


def make_foliage():
    g = Graph('Foliage')
    props = [
        ('BaseColor', g.prop('color', 'Base Color', '_BaseColor', (0.24, 0.36, 0.17, 1))),
        ('TipColor', g.prop('color', 'Tip Color', '_TipColor', (0.48, 0.58, 0.26, 1))),
        ('BaseMap', g.prop('tex', 'Leaf Map', '_BaseMap', 'grey')),
        ('NormalMap', g.prop('tex', 'Normal Map', '_NormalMap', normal=True)),
        ('Tiling', g.prop('float', 'Tiling Per Metre', '_Tiling', 1.6)),
        ('NormalStrength', g.prop('float', 'Normal Strength', '_NormalStrength', 1.0, rng=(0, 2))),
        ('Smoothness', g.prop('float', 'Smoothness', '_Smoothness', 0.25, rng=(0, 1))),
        ('Translucency', g.prop('float', 'Translucency', '_Translucency', 0.6, rng=(0, 2))),
        ('Variation', g.prop('float', 'Colour Variation', '_Variation', 0.6, rng=(0, 1))),
        ('UseUV', g.prop('float', 'Use Mesh UV', '_UseUV', 0.0, rng=(0, 1))),
        ('Cutoff', g.prop('float', 'Alpha Cutoff', '_Cutoff', 0.0, rng=(0, 1))),
        ('Sway', g.prop('float', 'Wind Sway', '_Sway', 1.0, rng=(0, 3))),
        ('Stiffness', g.prop('float', 'Stiffness Height', '_Stiffness', 4.0)),
        ('UseVertexColor', g.prop('float', 'Use Vertex Colour', '_UseVertexColor', 0.0, rng=(0, 1))),
        ('SwayFromVertex', g.prop('float', 'Sway From Vertex Alpha', '_SwayFromVertex', 0.0, rng=(0, 1))),
    ]
    pn = wire_props(g, props, y0=-500)
    pos, nrm, uv = g.position_node(2, -900, -700), g.normal_node(2, -900, -640), g.uv_node(-900, -580)
    pos_os, vcol = g.position_node(0, -500, -700), g.vertex_color_node(-500, -640)
    vin = [('PositionOS', 'v3'), ('VertexColor', 'v4'), ('Sway', 'v1'), ('Stiffness', 'v1'), ('SwayFromVertex', 'v1')]
    vf, vids = g.custom_function('OaraiFoliageVertex', vin, [('PositionOut', 'v3')], 0, -500, stage=1)
    g.edge(pos_os, 0, vf, vids['PositionOS']); g.edge(vcol, 0, vf, vids['VertexColor'])
    g.edge(pn['Sway'], 0, vf, vids['Sway']); g.edge(pn['Stiffness'], 0, vf, vids['Stiffness']); g.edge(pn['SwayFromVertex'], 0, vf, vids['SwayFromVertex'])
    inputs = [('PositionWS', 'v3'), ('NormalWS', 'v3'), ('UV', 'v4'), ('BaseMap', 'tex'), ('NormalMap', 'tex'), ('BaseColor', 'v4'),
              ('TipColor', 'v4'), ('Tiling', 'v1'), ('NormalStrength', 'v1'), ('Smoothness', 'v1'), ('Translucency', 'v1'),
              ('Variation', 'v1'), ('UseUV', 'v1'), ('VertexColor', 'v4'), ('UseVertexColor', 'v1')]
    outputs = [('Albedo', 'v3'), ('NormalOut', 'v3'), ('SmoothnessOut', 'v1'), ('Occlusion', 'v1'), ('Emission', 'v3'), ('Alpha', 'v1')]
    cf, ids = g.custom_function('OaraiFoliage', inputs, outputs, 0, 0, stage=2)
    g.edge(pos, 0, cf, ids['PositionWS']); g.edge(nrm, 0, cf, ids['NormalWS']); g.edge(uv, 0, cf, ids['UV'])
    for name in ('BaseMap', 'NormalMap', 'BaseColor', 'TipColor', 'Tiling', 'NormalStrength', 'Smoothness', 'Translucency', 'Variation', 'UseUV', 'UseVertexColor'):
        g.edge(pn[name], 0, cf, ids[name])
    fvcol = g.vertex_color_node(-500, -100)
    g.edge(fvcol, 0, cf, ids['VertexColor'])
    b = lit_blocks(g, clip=True)
    g.edge(vf, vids['PositionOut'], b['VertexDescription.Position'], 0)
    g.edge(cf, ids['Albedo'], b['SurfaceDescription.BaseColor'], 0)
    g.edge(cf, ids['NormalOut'], b['SurfaceDescription.NormalWS'], 0)
    g.edge(cf, ids['SmoothnessOut'], b['SurfaceDescription.Smoothness'], 0)
    g.edge(cf, ids['Occlusion'], b['SurfaceDescription.Occlusion'], 0)
    g.edge(cf, ids['Emission'], b['SurfaceDescription.Emission'], 0)
    g.edge(cf, ids['Alpha'], b['SurfaceDescription.Alpha'], 0)
    g.edge(pn['Cutoff'], 0, b['SurfaceDescription.AlphaClipThreshold'], 0)
    return g, {'lit': True, 'alpha_clip': True, 'render_face': 0}


def make_water():
    g = Graph('Water')
    props = [
        ('ShallowColor', g.prop('color', 'Shallow Color', '_ShallowColor', (0.30, 0.62, 0.66, 0.55))),
        ('DeepColor', g.prop('color', 'Deep Color', '_DeepColor', (0.05, 0.22, 0.33, 0.94))),
        ('FoamColor', g.prop('color', 'Foam Color', '_FoamColor', (0.92, 0.95, 0.95, 1))),
        ('DepthFade', g.prop('float', 'Depth Fade', '_DepthFade', 3.0)),
        ('WaveScale', g.prop('float', 'Wave Scale', '_WaveScale', 0.12)),
        ('WaveSpeed', g.prop('float', 'Wave Speed', '_WaveSpeed', 0.6)),
        ('WaveStrength', g.prop('float', 'Wave Strength', '_WaveStrength', 0.35, rng=(0, 2))),
        ('Smoothness', g.prop('float', 'Smoothness', '_Smoothness', 0.93, rng=(0, 1))),
        ('FoamAmount', g.prop('float', 'Foam Distance', '_FoamAmount', 0.8)),
    ]
    pn = wire_props(g, props)
    pos = g.position_node(2, -900, -500)
    scr = g.screen_position_node(-900, -440)
    depth = g.scene_depth_node(-600, -440)
    g.edge(scr, 0, depth, 0)
    inputs = [('PositionWS', 'v3'), ('ScreenPosition', 'v4'), ('SceneEyeDepth', 'v1'), ('ShallowColor', 'v4'), ('DeepColor', 'v4'),
              ('FoamColor', 'v4'), ('DepthFade', 'v1'), ('WaveScale', 'v1'), ('WaveSpeed', 'v1'), ('WaveStrength', 'v1'),
              ('Smoothness', 'v1'), ('FoamAmount', 'v1')]
    outputs = [('Albedo', 'v3'), ('NormalOut', 'v3'), ('SmoothnessOut', 'v1'), ('Emission', 'v3'), ('Alpha', 'v1')]
    cf, ids = g.custom_function('OaraiWater', inputs, outputs, 0, 0, stage=2)
    g.edge(pos, 0, cf, ids['PositionWS']); g.edge(scr, 0, cf, ids['ScreenPosition']); g.edge(depth, 1, cf, ids['SceneEyeDepth'])
    for name, _ in props:
        g.edge(pn[name], 0, cf, ids[name])
    b = lit_blocks(g, alpha=True)
    g.edge(cf, ids['Albedo'], b['SurfaceDescription.BaseColor'], 0)
    g.edge(cf, ids['NormalOut'], b['SurfaceDescription.NormalWS'], 0)
    g.edge(cf, ids['SmoothnessOut'], b['SurfaceDescription.Smoothness'], 0)
    g.edge(cf, ids['Emission'], b['SurfaceDescription.Emission'], 0)
    g.edge(cf, ids['Alpha'], b['SurfaceDescription.Alpha'], 0)
    return g, {'lit': True, 'surface': 1, 'cast_shadows': False}


def make_glass():
    g = Graph('Glass')
    props = [
        ('Tint', g.prop('color', 'Tint', '_BaseColor', (0.70, 0.80, 0.82, 1))),
        ('Opacity', g.prop('float', 'Opacity', '_Opacity', 0.18, rng=(0, 1))),
        ('Smoothness', g.prop('float', 'Smoothness', '_Smoothness', 0.95, rng=(0, 1))),
        ('NightGlow', g.prop('float', 'Night Window Glow', '_NightGlow', 0.0, rng=(0, 4))),
        ('GlowColor', g.prop('color', 'Glow Color', '_GlowColor', (1.0, 0.78, 0.5, 1), hdr=True)),
        ('WeatherExposure', g.prop('float', 'Weather Exposure', '_WeatherExposure', 0.0, rng=(0, 1))),
    ]
    pn = wire_props(g, props)
    pos, nrm = g.position_node(2, -900, -400), g.normal_node(2, -900, -320)
    inputs = [('PositionWS', 'v3'), ('NormalWS', 'v3'), ('Tint', 'v4'), ('Opacity', 'v1'), ('Smoothness', 'v1'), ('NightGlow', 'v1'),
              ('GlowColor', 'v4'), ('WeatherExposure', 'v1')]
    outputs = [('Albedo', 'v3'), ('NormalOut', 'v3'), ('SmoothnessOut', 'v1'), ('Emission', 'v3'), ('Alpha', 'v1')]
    cf, ids = g.custom_function('OaraiGlass', inputs, outputs, 0, 0, stage=2)
    g.edge(pos, 0, cf, ids['PositionWS']); g.edge(nrm, 0, cf, ids['NormalWS'])
    for name, _ in props:
        g.edge(pn[name], 0, cf, ids[name])
    b = lit_blocks(g, alpha=True)
    g.edge(cf, ids['Albedo'], b['SurfaceDescription.BaseColor'], 0)
    g.edge(cf, ids['NormalOut'], b['SurfaceDescription.NormalWS'], 0)
    g.edge(cf, ids['SmoothnessOut'], b['SurfaceDescription.Smoothness'], 0)
    g.edge(cf, ids['Emission'], b['SurfaceDescription.Emission'], 0)
    g.edge(cf, ids['Alpha'], b['SurfaceDescription.Alpha'], 0)
    return g, {'lit': True, 'surface': 1, 'render_face': 0, 'cast_shadows': False}


def make_sky():
    g = Graph('StylizedSky')
    props = [
        ('SunSize', g.prop('float', 'Sun Size', '_SunSize', 1.0, rng=(0.2, 4))),
        ('CloudScale', g.prop('float', 'Cloud Scale', '_CloudScale', 1.6)),
        ('Exposure', g.prop('float', 'Exposure', '_Exposure', 1.0, rng=(0, 3))),
    ]
    pn = wire_props(g, props)
    pos = g.position_node(0, -900, -400)
    cf, ids = g.custom_function('OaraiSky', [('PositionOS', 'v3'), ('SunSize', 'v1'), ('CloudScale', 'v1'), ('Exposure', 'v1')],
                                [('Color', 'v3')], 0, 0, stage=2)
    g.edge(pos, 0, cf, ids['PositionOS'])
    for name, _ in props:
        g.edge(pn[name], 0, cf, ids[name])
    b = {}
    y = -320
    for d in ('VertexDescription.Position', 'VertexDescription.Normal', 'VertexDescription.Tangent'):
        b[d] = g.block(d, 700, y); y += 50
    b['SurfaceDescription.BaseColor'] = g.block('SurfaceDescription.BaseColor', 700, 0)
    g.edge(cf, ids['Color'], b['SurfaceDescription.BaseColor'], 0)
    return g, {'lit': False, 'cast_shadows': False, 'receive_shadows': False, 'render_face': 0}


def write_hlsl_meta():
    for name, guid in HLSL_GUIDS.items():
        path = os.path.join(HLSL_DIR, name + '.meta')
        with open(path, 'w', encoding='utf-8', newline='\n') as f:
            f.write('fileFormatVersion: 2\nguid: %s\nShaderIncludeImporter:\n  externalObjects: {}\n  userData: \n'
                    '  assetBundleName: \n  assetBundleVariant: \n' % guid)


def main():
    os.makedirs(OUT, exist_ok=True)
    write_hlsl_meta()
    for maker in (make_stylized_surface, make_wet_surface, make_foliage, make_water, make_glass, make_sky):
        g, target = maker()
        path = os.path.join(OUT, g.name + '.shadergraph')
        g.write(path, target)
        print('wrote', os.path.relpath(path, ROOT), len(g.objects), 'objects')


if __name__ == '__main__':
    main()
